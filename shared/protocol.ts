/**
 * dsh-pet-mate wire protocol, version 1.
 *
 * One JSON object per line over the helper's stdin/stdout. The helper never
 * receives tool arguments, paths, reasons, or DSH identifiers.
 */

export const PROTOCOL_VERSION = 1 as const

export type PetState = 'idle' | 'thinking' | 'working' | 'waiting' | 'question' | 'error'

/**
 * A one-shot notification hint carried by the state message that caused it.
 * UI only: never persisted, never carries tool arguments or paths.
 */
export type PetEvent = 'completed' | 'error' | 'session-closed'

export type HostMessage =
  | { v: typeof PROTOCOL_VERSION; kind: 'hello' }
  | { v: typeof PROTOCOL_VERSION; kind: 'state'; state: PetState; text?: string; event?: PetEvent; session?: string }
  | { v: typeof PROTOCOL_VERSION; kind: 'approval-request'; requestId: number; action: string; detail?: string; pending?: number; session?: string }
  | { v: typeof PROTOCOL_VERSION; kind: 'question'; text: string; options?: readonly { label: string; description?: string }[]; session?: string }
  | { v: typeof PROTOCOL_VERSION; kind: 'approval-resolved'; requestId: number; outcome: string; remaining?: number }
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
  | { v: typeof PROTOCOL_VERSION; kind: 'cancel'; requestId: number }
  | { v: typeof PROTOCOL_VERSION; kind: 'pin'; sessionId?: string | null }
  | { v: typeof PROTOCOL_VERSION; kind: 'chat-context'; requestId: number }
  | { v: typeof PROTOCOL_VERSION; kind: 'sessions-open'; requestId: number }
  | { v: typeof PROTOCOL_VERSION; kind: 'closed' }

