import type { HelperProcess } from './helper-process.js'
import type { ApprovalOutcome, HelperMessage } from './protocol.js'

type ApprovalRequest = {
  agent?: { session?: { id?: string } }
  toolName?: string
  tool?: string
  reason?: string
  displayReason?: { readonly en: string; readonly [locale: string]: string }
  signal?: AbortSignal
}

type PendingApproval = {
  resolve: (outcome: ApprovalOutcome) => void
  onAbort?: () => void
  signal?: AbortSignal
  action: string
}

/**
 * How many approvals the pet owns at the same time. Approvals beyond this are
 * delegated to DSH's own approval surface, so the user can still answer them.
 */
const MAX_PENDING = 3

/**
 * Owns the DSH-side approval lifecycle. It claims up to MAX_PENDING approvals
 * so concurrent requests from one or several sessions are not dropped; the
 * helper queues the cards and shows them one at a time. Every lost channel
 * fails closed. The helper receives a coarse action label, never tool
 * arguments or paths.
 */
export class ApprovalBridge {
  private readonly pending = new Map<number, PendingApproval>()
  private nextRequestId = 0

  public constructor(
    private readonly helper: HelperProcess,
    /** Durable session title, when already known, for the card's source line. */
    private readonly sessionLabel?: (sessionId: string) => string | undefined,
  ) {}

  public request(
    request: ApprovalRequest,
    next: () => Promise<ApprovalOutcome>,
  ): Promise<ApprovalOutcome> {
    const sessionId = request.agent?.session?.id
    if (this.pending.size >= MAX_PENDING || sessionId === undefined || !this.helper.ready) return next()
    if (request.signal?.aborted) return Promise.resolve('cancelled')

    const requestId = ++this.nextRequestId
    const action = actionLabel(request.toolName ?? request.tool)
    const detail = approvalDetail(request)
    const label = this.sessionLabel?.(sessionId)?.trim()
    return new Promise<ApprovalOutcome>((resolve) => {
      const pending: PendingApproval = { resolve, signal: request.signal, action }
      if (request.signal !== undefined) {
        pending.onAbort = () => this.settle(requestId, 'cancelled')
        request.signal.addEventListener('abort', pending.onAbort, { once: true })
      }
      this.pending.set(requestId, pending)
      this.sendWaiting()
      this.helper.send({
        v: 1,
        kind: 'approval-request',
        requestId,
        action,
        ...(detail !== undefined ? { detail } : {}),
        ...(label !== undefined && label.length > 0 ? { session: label.slice(0, 40) } : {}),
        pending: this.pending.size,
      })
    })
  }

  public answer(message: HelperMessage): void {
    if (message.kind !== 'approval-answer') return
    if (message.outcome !== 'allowed-once' && message.outcome !== 'rejected') return
    this.settle(message.requestId, message.outcome)
  }

  public helperClosed(): void {
    for (const requestId of [...this.pending.keys()]) this.settle(requestId, 'unavailable')
  }

  private settle(requestId: number, outcome: ApprovalOutcome): void {
    const pending = this.pending.get(requestId)
    if (pending === undefined) return
    this.pending.delete(requestId)
    if (pending.signal !== undefined && pending.onAbort !== undefined) {
      pending.signal.removeEventListener('abort', pending.onAbort)
    }
    this.helper.send({
      v: 1,
      kind: 'approval-resolved',
      requestId,
      outcome,
      remaining: this.pending.size,
    })
    if (this.pending.size === 0) {
      this.helper.send({ v: 1, kind: 'state', state: 'idle', text: '已处理' })
    } else {
      this.sendWaiting()
    }
    pending.resolve(outcome)
  }

  /** Reflect the queue depth in the pet status line. */
  private sendWaiting(): void {
    if (this.pending.size === 0) return
    const first = this.pending.values().next().value
    const action = first?.action ?? ''
    const text = this.pending.size > 1 ? `等待审批（${this.pending.size} 个）` : `等待审批：${action}`
    this.helper.send({ v: 1, kind: 'state', state: 'waiting', text })
  }
}

function actionLabel(tool: string | undefined): string {
  switch (tool) {
    case 'pwsh':
    case 'bash':
    case 'shell':
      return '运行命令'
    case 'write':
    case 'edit':
    case 'apply_patch':
      return '写文件'
    case 'read':
    case 'glob':
    case 'grep':
      return '读取文件'
    case 'web_search':
    case 'web_fetch':
      return '访问网络'
    case 'plugin_manager':
      return '管理插件'
    case 'subagent':
    case 'workflow':
      return '调度任务'
    default:
      return '需要审批'
  }
}

/** A bounded, local-only explanation of the pending action. */
function approvalDetail(request: ApprovalRequest): string | undefined {
  const displayed = request.displayReason
  const text = displayed?.['zh-CN'] ?? displayed?.['zh'] ?? displayed?.en ?? request.reason
  if (typeof text !== 'string') return undefined
  let normalized = text.replace(/\s+/g, ' ').trim()
  // DSH prefixes the escalation reason with a permission sentence; the card
  // only needs the human part ("what will this do").
  normalized = normalized
    .replace(/^允许本次操作使用\s+.*?权限[：:]\s*/, '')
    .replace(/^Allow this operation to use\s+.*?permission[：:]\s*/i, '')
    .trim()
  if (normalized.length === 0) return undefined
  return normalized.length > 100 ? `${normalized.slice(0, 99)}…` : normalized
}
