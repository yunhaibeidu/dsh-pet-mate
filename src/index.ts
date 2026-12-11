import { ApprovalBridge } from './approval-bridge.js'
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
}

export function apply(ctx: PetContext): void {
  const helper = new HelperProcess(ctx.logger)
  const bridge = new ApprovalBridge(helper)
  const status = new StatusBridge(helper)

  helper.on('ready', () => {
    helper.send({ v: 1, kind: 'hello' })
    helper.send({ v: 1, kind: 'state', state: 'idle', text: '已连接' })
  })
  helper.on('message', (message: HelperMessage) => {
    bridge.answer(message)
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
