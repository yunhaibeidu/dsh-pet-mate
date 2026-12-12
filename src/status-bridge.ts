import type { HelperProcess } from './helper-process.js'
import type { PetEvent, PetState } from './protocol.js'

type SessionObserverContext = {
  on?: {
    (name: 'session/event', listener: (session: unknown, event: unknown) => void): unknown
    (name: 'session/disposed', listener: (session: unknown) => void): unknown
    (name: 'agent/assistant-stream', listener: (payload: unknown) => void): unknown
  }
}

/**
 * Projects the most recent visible DSH session activity onto the pet's status
 * text. Subagent sessions are ignored; the pet follows the latest main session.
 */
export class StatusBridge {
  private lastSession?: string
  private pinnedSession?: string
  private lastReply = ''
  private lastKey = ''
  private readonly replyListeners = new Set<(text: string, completed: boolean, sessionId?: string) => void>()

  /** Session id → display title, fed by events and the session list. */
  public onTitle?: (sessionId: string, title: string) => void

  public constructor(private readonly helper: HelperProcess) {}

  /**
   * When a session is pinned, the pet only follows that session's activity, so
   * the status and the chat stay on one conversation instead of jumping to
   * whichever session was touched last. Pass undefined to follow the latest.
   */
  public setPinnedSession(sessionId?: string): void {
    this.pinnedSession = sessionId !== undefined && sessionId.length > 0 ? sessionId : undefined
  }

  public get pinnedSessionId(): string | undefined {
    return this.pinnedSession
  }

  public onReply(listener: (text: string, completed: boolean, sessionId?: string) => void): () => void {
    this.replyListeners.add(listener)
    return () => this.replyListeners.delete(listener)
  }

  /** The most recent main session, used as the pet dialogue target. */
  public get lastSessionId(): string | undefined {
    return this.lastSession
  }

  public get lastReplyText(): string | undefined {
    const text = this.lastReply.trim()
    return text.length === 0 ? undefined : text
  }

  public start(ctx: SessionObserverContext): void {
    ctx.on?.('session/event', (session, event) => {
      try {
        this.onSessionEvent(session, event)
      } catch {
        // A malformed event must never affect the host.
      }
    })
    ctx.on?.('session/disposed', (session) => {
      const id = readSessionId(session)
      if (id === undefined) return
      if (this.pinnedSession !== undefined) {
        if (id === this.pinnedSession) this.publish('idle', '会话已关闭', 'session-closed', id)
        return
      }
      if (id === this.lastSession) {
        this.lastSession = undefined
        this.publish('idle', '会话已关闭', 'session-closed', id)
      }
    })
    ctx.on?.('agent/assistant-stream', (payload) => {
      try {
        this.onAssistantStream(payload)
      } catch {
        // Transient chunks are best effort.
      }
    })
  }

  private onSessionEvent(session: unknown, event: unknown): void {
    const sessionId = readSessionId(session)
    if (sessionId === undefined || isSubagent(session)) return
    if (this.pinnedSession !== undefined && sessionId !== this.pinnedSession) return
    const type = readString(event, 'type')
    if (type === undefined) return
    this.rememberTitle(session)

    if (type === 'turn/start' || type === 'step/start') {
      this.touch(sessionId)
      this.publish('thinking', '思考中…')
      return
    }
    if (type === 'tool/call') {
      this.touch(sessionId)
      const data = readRecord(event, 'data')
      const name = readString(data, 'name')
      if (name === 'ask_user_question') {
        this.publish('question', '等待你的回答')
        const payload = questionPayload(readString(data, 'arguments'))
        if (payload !== undefined) {
          this.helper.send({ v: 1, kind: 'question', text: payload.text, options: payload.options, session: sessionId })
        }
        return
      }
      this.publish('working', '工作中…')
      return
    }
    if (type === 'tool/result') {
      this.touch(sessionId)
      this.publish('working', '工作中…')
      return
    }
    if (type === 'approval/asked') {
      this.touch(sessionId)
      this.publish('waiting', '等待你的操作')
      return
    }
    if (type === 'approval/decided') {
      this.touch(sessionId)
      this.publish('thinking', '思考中…')
      return
    }
    if (type === 'assistant/chunk' || type === 'assistant/live-chunk') {
      const chunk = readRecord(readRecord(event, 'data'), 'chunk')
      if (readString(chunk, 'type') === 'text-delta') {
        const text = readString(chunk, 'text')
        if (text !== undefined && text.length > 0) this.appendReply(text, false, sessionId)
        this.touch(sessionId)
        this.publish('working', '回复中…')
      }
      return
    }
    if (type === 'assistant/message') {
      const content = readArray(readRecord(readRecord(event, 'data'), 'message'), 'content')
      const text = content
        ?.filter((block) => readString(block, 'type') === 'text')
        .map((block) => readString(block, 'text') ?? '')
        .join('\n')
      if (text !== undefined && text.length > 0) this.appendReply(text, true, sessionId)
      this.touch(sessionId)
      this.publish('working', '回复中…')
      return
    }
    if (type === 'turn/end') {
      const kind = readString(readRecord(readRecord(event, 'data'), 'reason'), 'kind')
      this.touch(sessionId)
      if (kind === 'completed') this.publish('idle', '已完成', 'completed', sessionId)
      else if (kind === 'error' || kind === 'max-tokens') this.publish('error', '发生错误', 'error', sessionId)
      else this.publish('idle', '空闲')
      this.emitReply(true, sessionId)
    }
  }

  private onAssistantStream(payload: unknown): void {
    const value = readRecord(payload)
    const session = readRecord(value, 'agent')
    const sessionId = readSessionId(readRecord(session, 'session'))
    if (sessionId === undefined || isSubagent(readRecord(session, 'session'))) return
    if (this.pinnedSession !== undefined && sessionId !== this.pinnedSession) return
    this.rememberTitle(readRecord(session, 'session'))
    const frame = readRecord(value, 'frame')
    if (readString(frame, 'type') !== 'chunk') return
    const chunk = readRecord(frame, 'chunk')
    if (readString(chunk, 'type') !== 'text-delta') return
    const text = readString(chunk, 'text')
    if (text === undefined || text.length === 0) return
    this.appendReply(text, false, sessionId)
    this.touch(sessionId)
    this.publish('working', '回复中…')
  }

  private appendReply(text: string, reset = false, sessionId?: string): void {
    const next = reset ? text : this.lastReply + text
    this.lastReply = next.length > 1200 ? next.slice(-1200) : next
    this.emitReply(false, sessionId)
  }

  private emitReply(completed: boolean, sessionId?: string): void {
    const text = this.lastReply.trim()
    if (text.length === 0) return
    for (const listener of this.replyListeners) {
      try {
        listener(text, completed, sessionId)
      } catch {
        // A broken UI listener must never affect the host.
      }
    }
  }

  private touch(sessionId: string): void {
    this.lastSession = sessionId
  }

  /** Learn the durable session title for approval cards and notifications. */
  private rememberTitle(session: unknown): void {
    const id = readSessionId(session)
    if (id === undefined || this.onTitle === undefined) return
    const projections = readRecord(session, 'projections')
    const values = readRecord(projections, 'values')
    const title = readString(values, 'title')
    if (title === undefined || title.trim().length === 0) return
    this.onTitle(id, title.trim().slice(0, 80))
  }

  private publish(state: PetState, text: string, event?: PetEvent, session?: string): void {
    if (!this.helper.ready) return
    if (event === undefined) {
      const key = `${state}\u0000${text}`
      if (key === this.lastKey) return
      this.lastKey = key
      this.helper.send({ v: 1, kind: 'state', state, text })
      return
    }
    // One-shot notifications must not be swallowed by the status dedupe: two
    // turns can finish with identical text while every intermediate state also
    // repeats. Reset the key so the next plain update is still delivered.
    this.lastKey = ''
    this.helper.send({
      v: 1,
      kind: 'state',
      state,
      text,
      event,
      ...(session !== undefined ? { session } : {}),
    })
  }
}

function questionPayload(argumentsText: string | undefined): { text: string; options: { label: string; description?: string }[] } | undefined {
  if (argumentsText === undefined) return undefined
  try {
    const parsed: unknown = JSON.parse(argumentsText)
    const list = readArray(readRecord(parsed), 'questions')
    const first = list?.[0]
    const text = readString(first, 'question')
    if (text === undefined) return undefined
    const options = (readArray(first, 'options') ?? []).flatMap((option) => {
      const label = readString(option, 'label')
      if (label === undefined) return []
      const description = readString(option, 'description')
      return [description === undefined ? { label } : { label, description }]
    })
    return { text, options }
  } catch {
    return undefined
  }
}

function readRecord(value: unknown, key?: string): Record<string, unknown> | undefined {
  if (value === null || typeof value !== 'object' || Array.isArray(value)) return undefined
  const candidate = key === undefined ? value : (value as Record<string, unknown>)[key]
  if (candidate === null || typeof candidate !== 'object' || Array.isArray(candidate)) return undefined
  return candidate as Record<string, unknown>
}

function readString(value: unknown, key: string): string | undefined {
  if (value === null || typeof value !== 'object' || Array.isArray(value)) return undefined
  const candidate = (value as Record<string, unknown>)[key]
  return typeof candidate === 'string' ? candidate : undefined
}

function readArray(value: unknown, key: string): readonly unknown[] | undefined {
  if (value === null || typeof value !== 'object' || Array.isArray(value)) return undefined
  const candidate = (value as Record<string, unknown>)[key]
  return Array.isArray(candidate) ? candidate : undefined
}

function readSessionId(value: unknown): string | undefined {
  const id = readString(value, 'id')
  return id !== undefined && id.length > 0 ? id : undefined
}

function isSubagent(value: unknown): boolean {
  const depth = readRecord(value, 'header')
  if (depth === undefined) return false
  const valueDepth = depth.delegationDepth
  return typeof valueDepth === 'number' && valueDepth > 0
}


