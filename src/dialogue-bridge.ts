import { randomUUID } from 'node:crypto'
import { appendFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join } from 'node:path'

import type { HelperProcess, HelperLogger } from './helper-process.js'
import type { HelperMessage } from './protocol.js'
import type { StatusBridge } from './status-bridge.js'

type AgentLike = {
  status?: string
  followup?: (message: unknown) => Promise<unknown>
  /** DSH's user-stop API: `agent.cancel({ kind: 'user' })`. */
  cancel?: (cause: unknown, options?: { keepInbox?: boolean }) => void
}

type AgentsService = {
  get?: (sessionId: string) => AgentLike | undefined
  resume?: (options: { resumeSessionId: string }) => Promise<{ agent?: AgentLike } | undefined> | { agent?: AgentLike } | undefined
}

type GatewayLike = {
  invoke?: (request: {
    namespace: string
    method: string
    args: Record<string, unknown>
    peer: unknown
  }) => Promise<unknown>
}

export type DialogueContext = {
  agents?: AgentsService
  typertGateway?: GatewayLike
  logger?: HelperLogger
  /** Learn session titles for approval cards and notifications. */
  onSessionTitle?: (sessionId: string, title: string) => void
}

const MAX_INPUT_CHARS = 4000

/**
 * Minimal pet dialogue bridge: sends one text message to the most recently
 * active main session through DSH's public agents service. It deliberately
 * owns no history, preview, attachments, or persistence.
 */
export class DialogueBridge {
  public constructor(
    private readonly helper: HelperProcess,
    private readonly status: StatusBridge,
    private readonly ctx: DialogueContext,
  ) {
    this.diag(`init agents=${ctx.agents === undefined ? 'no' : 'yes'} gateway=${ctx.typertGateway === undefined ? 'no' : 'yes'}`)
    this.status.onReply((text, completed, sessionId) => this.onReply(text, completed, sessionId))
  }

  private fallbackSessionId?: string
  private activeRequestId?: number
  private activeSessionId?: string
  private activeAgent?: AgentLike
  private lastReplySentAt = 0
  private pendingReply?: { text: string; completed: boolean }
  private replyTimer?: ReturnType<typeof setTimeout>

  private diag(entry: string): void {
    try {
      appendFileSync(join(tmpdir(), 'dsh-pet-mate-chat.log'), `${new Date().toISOString()} ${entry}\n`)
    } catch {
      // Diagnostics must never affect the chat.
    }
  }

  public async handle(message: HelperMessage): Promise<void> {
    if (message.kind === 'chat-context') {
      const text = this.status.lastReplyText
      this.helper.send({
        v: 1,
        kind: 'chat-context',
        requestId: message.requestId,
        ...(text === undefined ? {} : { text }),
      })
      return
    }
    if (message.kind === 'sessions-open') {
      const items = await this.fetchSessions()
      this.helper.send({ v: 1, kind: 'sessions', requestId: message.requestId, items })
      return
    }
    if (message.kind === 'cancel') {
      this.cancel(message.requestId)
      return
    }
    if (message.kind !== 'input') return
    const text = message.text.trim()
    if (text.length === 0) {
      this.sendStatus(message.requestId, 'rejected')
      return
    }
    if (text.length > MAX_INPUT_CHARS) {
      this.sendStatus(message.requestId, 'rejected')
      return
    }

    const sessionId = message.sessionId ?? await this.resolveSessionId()
    if (sessionId === undefined) {
      this.sendStatus(message.requestId, 'no-session')
      return
    }

    const agent = await this.findAgent(sessionId)
    if (agent === undefined || typeof agent.followup !== 'function') {
      this.sendStatus(message.requestId, 'session-unavailable')
      return
    }

    // DSH's public UserMessage shape; the platform supplies message ids via
    // the same branded string convention.
    const userMessage = {
      id: randomUUID(),
      role: 'user' as const,
      content: [{ type: 'text' as const, text }],
      source: { kind: 'user' as const },
    }

    this.activeRequestId = message.requestId
    this.activeSessionId = sessionId
    this.activeAgent = agent
    this.pendingReply = undefined
    const state = agent.status === 'running' ? 'queued' : 'sent'
    this.sendStatus(message.requestId, state)
    try {
      await agent.followup(userMessage)
      this.diag(`followup ok session=${sessionId}`)
    } catch (error) {
      this.diag(`followup error session=${sessionId} ${error instanceof Error ? error.message : String(error)}`)
      this.ctx.logger?.warn?.(`dsh-pet-mate: pet input rejected: ${error instanceof Error ? error.message : String(error)}`)
      this.activeRequestId = undefined
      this.activeSessionId = undefined
      this.activeAgent = undefined
      this.sendStatus(message.requestId, 'rejected')
    }
  }

  /**
   * Stops the turn started from the pet, with the same cause DSH uses for the
   * user's own stop button, so the model sees an ordinary user cancellation.
   * The turn's streaming text stops arriving; no history is persisted.
   */
  private cancel(requestId: number): void {
    if (this.activeRequestId === undefined || this.activeRequestId !== requestId) {
      this.sendStatus(requestId, 'rejected')
      return
    }
    const agent = this.activeAgent
    const sessionId = this.activeSessionId
    this.activeRequestId = undefined
    this.activeSessionId = undefined
    this.activeAgent = undefined
    this.pendingReply = undefined
    if (this.replyTimer !== undefined) {
      clearTimeout(this.replyTimer)
      this.replyTimer = undefined
    }
    try {
      agent?.cancel?.({ kind: 'user' })
      this.diag(`cancel ok session=${sessionId ?? '-'}`)
    } catch (error) {
      this.diag(`cancel error session=${sessionId ?? '-'} ${error instanceof Error ? error.message : String(error)}`)
    }
    this.sendStatus(requestId, 'cancelled')
  }

  private onReply(text: string, completed: boolean, sessionId?: string): void {
    if (this.activeRequestId === undefined) return
    if (sessionId !== undefined && this.activeSessionId !== undefined && sessionId !== this.activeSessionId) return
    if (completed) {
      if (this.replyTimer !== undefined) clearTimeout(this.replyTimer)
      this.replyTimer = undefined
      this.pendingReply = undefined
      this.sendReply(text, true)
      this.activeRequestId = undefined
      this.activeSessionId = undefined
      this.activeAgent = undefined
      return
    }

    const now = Date.now()
    if (now - this.lastReplySentAt >= 60) {
      this.sendReply(text, false)
      this.lastReplySentAt = now
      return
    }
    this.pendingReply = { text, completed: false }
    if (this.replyTimer !== undefined) return
    this.replyTimer = setTimeout(() => {
      this.replyTimer = undefined
      const pending = this.pendingReply
      this.pendingReply = undefined
      if (pending !== undefined && this.activeRequestId !== undefined) {
        this.sendReply(pending.text, pending.completed)
        this.lastReplySentAt = Date.now()
      }
    }, 60)
  }

  private sendReply(text: string, completed: boolean): void {
    if (this.activeRequestId === undefined) return
    this.helper.send({
      v: 1,
      kind: 'chat-reply',
      requestId: this.activeRequestId,
      text,
      completed,
    })
  }

  private sendStatus(requestId: number, status: string): void {
    this.helper.send({ v: 1, kind: 'input-status', requestId, status })
  }

  private async findAgent(sessionId: string): Promise<AgentLike | undefined> {
    const direct = this.ctx.agents?.get?.(sessionId)
    if (direct !== undefined) {
      this.diag(`agent=get session=${sessionId}`)
      return direct
    }
    const resume = this.ctx.agents?.resume
    if (typeof resume === 'function') {
      try {
        const result = await resume({ resumeSessionId: sessionId })
        if (result?.agent !== undefined) {
          this.diag(`agent=resume session=${sessionId}`)
          return result.agent
        }
      } catch (error) {
        this.diag(`resume error session=${sessionId} ${error instanceof Error ? error.message : String(error)}`)
      }
    }
    this.diag(`agent=none session=${sessionId}`)
    return undefined
  }

  /**
   * The event-driven last session is the normal target. Before any event has
   * arrived (for example right after the helper starts), fall back to the first
   * entry from DSH's session list so an already-open session is usable.
   */
  private async resolveSessionId(): Promise<string | undefined> {
    const recent = this.status.lastSessionId
    if (recent !== undefined) {
      this.diag(`target=last session=${recent}`)
      return recent
    }
    if (this.fallbackSessionId !== undefined) return this.fallbackSessionId

    const sessions = await this.fetchSessions()
    const first = sessions[0]
    if (first !== undefined) {
      this.fallbackSessionId = first.id
      this.diag(`target=first session=${first.id}`)
      return first.id
    }
    this.diag('target=none')
    return undefined
  }

  private async fetchSessions(): Promise<Array<{ id: string; title: string }>> {
    const gateway = this.ctx.typertGateway
    if (gateway?.invoke === undefined) {
      this.diag('sessions gateway=missing')
      return []
    }
    try {
      const peer = {
        principal: { kind: 'owner' as const },
        signal: new AbortController().signal,
        interactions: 'answer' as const,
      }
      const value = await gateway.invoke({
        namespace: 'session',
        method: 'list',
        args: { _request: {} },
        peer,
      })
      const record = value as { items?: unknown } | undefined
      const items = Array.isArray(value)
        ? value
        : Array.isArray(record?.items)
          ? record.items
          : []
      const sessions: Array<{ id: string; title: string }> = []
      for (const item of items) {
        if (item === null || typeof item !== 'object') continue
        const candidate = item as Record<string, unknown>
        // Blank sessions are DSH's placeholder/new sessions: they have no
        // durable title and are not useful as a chat target.
        if (candidate.blank === true) continue
        if (candidate.archived === true) continue
        const id = typeof candidate.id === 'string'
          ? candidate.id
          : typeof candidate.sessionId === 'string'
            ? candidate.sessionId
            : undefined
        if (id === undefined || id.length === 0) continue
        const title = readSessionTitle(candidate) ?? '未命名会话'
        sessions.push({ id, title })
        this.ctx.onSessionTitle?.(id, title)
      }
      this.diag(`session.list items=${sessions.length}`)
      return sessions.slice(0, 50)
    } catch (error) {
      this.diag(`session.list error ${error instanceof Error ? error.message : String(error)}`)
      this.ctx.logger?.warn?.(`dsh-pet-mate: session list failed: ${error instanceof Error ? error.message : String(error)}`)
      return []
    }
  }
}

function readSessionTitle(value: Record<string, unknown>): string | undefined {
  // DSH exposes the durable display title under projections.values.title.
  const projections = value.projections
  if (projections !== null && typeof projections === 'object' && !Array.isArray(projections)) {
    const values = (projections as Record<string, unknown>).values
    if (values !== null && typeof values === 'object' && !Array.isArray(values)) {
      const projected = (values as Record<string, unknown>).title
      if (typeof projected === 'string' && projected.trim().length > 0) {
        return projected.trim().slice(0, 120)
      }
    }
  }
  for (const key of ['title', 'name', 'label', 'preview', 'summary']) {
    const candidate = value[key]
    if (typeof candidate === 'string' && candidate.trim().length > 0) {
      return candidate.trim().slice(0, 120)
    }
  }
  return undefined
}
