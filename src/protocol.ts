/**
 * Host-side copy of the protocol contract. `shared/protocol.ts` is the
 * documentation copy; the host build only includes `src/`.
 */

export const PROTOCOL_VERSION = 1 as const

export type PetState = 'idle' | 'thinking' | 'working' | 'waiting' | 'error'

export type ApprovalOutcome = 'allowed-once' | 'rejected' | 'cancelled' | 'unavailable'

export type HostMessage =
  | { v: typeof PROTOCOL_VERSION; kind: 'hello' }
  | { v: typeof PROTOCOL_VERSION; kind: 'state'; state: PetState; text?: string }
  | { v: typeof PROTOCOL_VERSION; kind: 'approval-request'; requestId: number; action: string; detail?: string }
  | { v: typeof PROTOCOL_VERSION; kind: 'approval-resolved'; requestId: number; outcome: string }
  | { v: typeof PROTOCOL_VERSION; kind: 'input-status'; requestId: number; status: string; text?: string }
  | { v: typeof PROTOCOL_VERSION; kind: 'chat-context'; requestId: number; text?: string }
  | { v: typeof PROTOCOL_VERSION; kind: 'sessions'; requestId: number; items: readonly { id: string; title: string }[] }
  | { v: typeof PROTOCOL_VERSION; kind: 'chat-reply'; requestId: number; text: string; completed: boolean }
  | { v: typeof PROTOCOL_VERSION; kind: 'shutdown' }

export type HelperMessage =
  | { v: typeof PROTOCOL_VERSION; kind: 'ready' }
  | {
      v: typeof PROTOCOL_VERSION
      kind: 'approval-answer'
      requestId: number
      outcome: 'allowed-once' | 'rejected'
    }
  | { v: typeof PROTOCOL_VERSION; kind: 'input'; requestId: number; text: string; sessionId?: string }
  | { v: typeof PROTOCOL_VERSION; kind: 'chat-context'; requestId: number }
  | { v: typeof PROTOCOL_VERSION; kind: 'sessions-open'; requestId: number }
  | { v: typeof PROTOCOL_VERSION; kind: 'closed' }
