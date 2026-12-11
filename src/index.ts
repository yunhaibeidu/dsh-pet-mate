import { ApprovalBridge } from './approval-bridge.js'
import { HelperProcess, type HelperLogger } from './helper-process.js'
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
  on?: (
    name: 'approval/request',
    listener: (
      request: ApprovalRequest,
      next: () => Promise<ApprovalOutcome>,
    ) => Promise<ApprovalOutcome>,
    prepend?: boolean,
  ) => void
  effect?: (callback: () => (() => void) | void) => void
}

export function apply(ctx: PetContext): void {
  const helper = new HelperProcess(ctx.logger)
  const bridge = new ApprovalBridge(helper)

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
}
