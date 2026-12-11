import { ApprovalBridge } from './approval-bridge.js'
import { DialogueBridge } from './dialogue-bridge.js'
import { HelperProcess, type HelperLogger } from './helper-process.js'
import { StatusBridge } from './status-bridge.js'
import type { ApprovalOutcome, HelperMessage } from './protocol.js'

export const name = 'dsh-pet-mate'

type ApprovalRequest = {
  agent?: { session?: { id?: string } }
  toolName?: string
  tool?: string
  signal?: AbortSignal
}

type PetContext = {
  logger?: HelperLogger
  on?: {
    (
      name: 'approval/request',
      listener: (
        request: ApprovalRequest,
        next: () => Promise<ApprovalOutcome>,
      ) => Promise<ApprovalOutcome>,
      prepend?: boolean,
    ): unknown
    (name: 'session/event', listener: (session: unknown, event: unknown) => void): unknown
    (name: 'session/disposed', listener: (session: unknown) => void): unknown
    (name: 'agent/assistant-stream', listener: (payload: unknown) => void): unknown
  }
  effect?: (callback: () => (() => void) | void) => void
  agents?: {
    get?: (sessionId: string) => { status?: string; followup?: (message: unknown) => Promise<unknown> } | undefined
  }
  typertGateway?: {
    invoke?: (request: {
      namespace: string
      method: string
      args: Record<string, unknown>
      peer: unknown
    }) => Promise<unknown>
  }
}

export function apply(ctx: PetContext): void {
  const helper = new HelperProcess(ctx.logger)
  const bridge = new ApprovalBridge(helper)
  const status = new StatusBridge(helper)
  const dialogue = new DialogueBridge(helper, status, ctx)

  helper.on('ready', () => {
    helper.send({ v: 1, kind: 'hello' })
    helper.send({ v: 1, kind: 'state', state: 'idle', text: '已连接' })
  })
  helper.on('message', (message: HelperMessage) => {
    if (message.kind === 'approval-answer') bridge.answer(message)
    else if (message.kind === 'input' || message.kind === 'chat-context') void dialogue.handle(message)
  })
  helper.on('closed', () => {
    bridge.helperClosed()
  })

  if (ctx.effect !== undefined) {
    ctx.effect(() => {
      helper.start()
      return () => {
        bridge.helperClosed()
        helper.dispose()
      }
    })
  } else {
    helper.start()
  }

  ctx.on?.('approval/request', (request, next) => bridge.request(request, next), true)
  status.start(ctx)
}
