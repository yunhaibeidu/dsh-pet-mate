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
      options?: { prepend?: boolean },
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
  // Session id → durable title, fed by session events and the session list; used
  // for approval cards and the "which session" line.
  const titles = new Map<string, string>()

  const status = new StatusBridge(helper)
  status.onTitle = (sessionId, title) => titles.set(sessionId, title)
  const bridge = new ApprovalBridge(helper, (sessionId) => titles.get(sessionId))
  const agents = ctx.get?.('agents') as DialogueContext['agents']
  const typertGateway = ctx.get?.('typertGateway') as DialogueContext['typertGateway']
  const dialogue = new DialogueBridge(helper, status, {
    agents,
    typertGateway,
    logger: ctx.logger,
    onSessionTitle: (sessionId, title) => titles.set(sessionId, title),
  })

  let disposed = false
  let restarts = 0
  let readyAt = 0
  let restartTimer: ReturnType<typeof setTimeout> | undefined

  // Watchdog: a helper that dies while DSH keeps running is respawned, so the
  // pet comes back without restarting DSH. Crash loops stop after three tries.
  const scheduleRestart = (): void => {
    if (disposed || restartTimer !== undefined) return
    if (restarts >= 3) {
      ctx.logger?.warn?.('dsh-pet-mate: helper keeps closing; giving up until DSH restarts')
      return
    }
    restarts += 1
    restartTimer = setTimeout(() => {
      restartTimer = undefined
      if (disposed) return
      ctx.logger?.info?.('dsh-pet-mate: restarting the desktop helper')
      helper.start()
    }, 1000)
  }

  helper.on('ready', () => {
    readyAt = Date.now()
    helper.send({ v: 1, kind: 'hello' })
    helper.send({ v: 1, kind: 'state', state: 'idle', text: '已连接' })
  })
  helper.on('message', (message: HelperMessage) => {
    if (message.kind === 'approval-answer') bridge.answer(message)
    else if (message.kind === 'pin') {
      status.setPinnedSession(typeof message.sessionId === 'string' ? message.sessionId : undefined)
    } else if (message.kind === 'input' || message.kind === 'chat-context' || message.kind === 'sessions-open') {
      void dialogue.handle(message)
    }
  })
  helper.on('closed', () => {
    bridge.helperClosed()
    // A helper that ran for a while is a crash, not a crash loop.
    if (readyAt > 0 && Date.now() - readyAt > 30_000) restarts = 0
    scheduleRestart()
  })

  if (ctx.effect !== undefined) {
    ctx.effect(() => {
      helper.start()
      return () => {
        disposed = true
        if (restartTimer !== undefined) clearTimeout(restartTimer)
        bridge.helperClosed()
        helper.dispose()
      }
    })
  } else {
    helper.start()
  }

  ctx.on?.('approval/request', (request, next) => bridge.request(request, next), { prepend: true })
  status.start(ctx)
}
