import { randomUUID } from 'node:crypto'

import type { HelperProcess, HelperLogger } from './helper-process.js'
import type { HelperMessage } from './protocol.js'
import type { StatusBridge } from './status-bridge.js'

type AgentLike = {
  status?: string
  followup?: (message: unknown) => Promise<unknown>
}

type AgentsService = {
  get?: (sessionId: string) => AgentLike | undefined
}

type DialogueContext = {
  agents?: AgentsService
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
  ) {}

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

    const sessionId = this.status.lastSessionId
    if (sessionId === undefined) {
      this.sendStatus(message.requestId, 'no-session')
      return
    }

    const agent = this.ctx.agents?.get?.(sessionId)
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
    } catch (error) {
      this.ctx.logger?.warn?.(`dsh-pet-mate: pet input rejected: ${error instanceof Error ? error.message : String(error)}`)
      this.sendStatus(message.requestId, 'rejected')
    }
  }

  private sendStatus(requestId: number, status: string): void {
    this.helper.send({ v: 1, kind: 'input-status', requestId, status })
  }
}
