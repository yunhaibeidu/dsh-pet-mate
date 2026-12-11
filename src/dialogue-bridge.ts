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
  }

  private fallbackSessionId?: string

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

    const sessionId = await this.resolveSessionId()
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

    const state = agent.status === 'running' ? 'queued' : 'sent'
    this.sendStatus(message.requestId, state)
    try {
      await agent.followup(userMessage)
      this.diag(`followup ok session=${sessionId}`)
    } catch (error) {
      this.diag(`followup error session=${sessionId} ${error instanceof Error ? error.message : String(error)}`)
      this.ctx.logger?.warn?.(`dsh-pet-mate: pet input rejected: ${error instanceof Error ? error.message : String(error)}`)
      this.sendStatus(message.requestId, 'rejected')
    }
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

    const gateway = this.ctx.typertGateway
    if (gateway?.invoke === undefined) {
      this.diag('target=none gateway=missing')
      return undefined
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
      this.diag(`session.list items=${items.length}`)
      for (const item of items) {
        if (item === null || typeof item !== 'object') continue
        const candidate = item as Record<string, unknown>
        const id = typeof candidate.id === 'string'
          ? candidate.id
          : typeof candidate.sessionId === 'string'
            ? candidate.sessionId
            : undefined
        if (id !== undefined && id.length > 0) {
          this.fallbackSessionId = id
          this.diag(`target=first session=${id}`)
          return id
        }
      }
    } catch (error) {
      this.diag(`session.list error ${error instanceof Error ? error.message : String(error)}`)
      this.ctx.logger?.warn?.(`dsh-pet-mate: session list failed: ${error instanceof Error ? error.message : String(error)}`)
    }
    this.diag('target=none')
    return undefined
  }
}
