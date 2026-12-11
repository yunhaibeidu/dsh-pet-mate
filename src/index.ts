import { ApprovalBridge } from './approval-bridge.js'
import { DialogueBridge, type DialogueContext } from './dialogue-bridge.js'
import { HelperProcess, type HelperLogger } from './helper-process.js'
import { StatusBridge } from './status-bridge.js'
import type { ApprovalOutcome, HelperMessage } from './protocol.js'

export const name = 'dsh-pet-mate'

// Cordis only exposes these services after the plugin declares the dependency.
// Reading ctx.agents without this list throws "cannot get property agents
// without inject"; ctx.typertGateway is likewise unstable across reloads.
export const inject = ['agents', 'typertGateway'] as const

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
  get?: (name: string) => unknown
}

export function apply(ctx: PetContext): void {
  const helper = new HelperProcess(ctx.logger)
  const bridge = new ApprovalBridge(helper)
  const status = new StatusBridge(helper)
  const agents = ctx.get?.('agents') as DialogueContext['agents']
  const typertGateway = ctx.get?.('typertGateway') as DialogueContext['typertGateway']
  const dialogue = new DialogueBridge(helper, status, {
    agents,
    typertGateway,
    logger: ctx.logger,
  })

  helper.on('ready', () => {
    helper.send({ v: 1, kind: 'hello' })
    helper.send({ v: 1, kind: 'state', state: 'idle', text: '已连接' })
  })
  helper.on('message', (message: HelperMessage) => {
    if (message.kind === 'approval-answer') bridge.answer(message)
    else if (message.kind === 'input' || message.kind === 'chat-context' || message.kind === 'sessions-open') void dialogue.handle(message)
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
