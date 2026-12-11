/**
 * dsh-pet-mate host scaffold.
 *
 * The desktop helper and the pet UI land next. This entry point keeps the
 * bundle loadable and reserves the approval hook, delegating every request
 * for now so DSH's normal answerers still decide.
 */

export const name = 'dsh-pet-mate'

type ApprovalOutcome = 'allowed-once' | 'rejected' | 'cancelled' | 'unavailable'

type PetHostContext = {
  logger?: {
    info?: (message: string) => void
  }
  on?: (
    name: 'approval/request',
    listener: (request: unknown, next: () => Promise<ApprovalOutcome>) => Promise<ApprovalOutcome>,
    prepend?: boolean,
  ) => void
}

export function apply(ctx: PetHostContext): void {
  ctx.logger?.info?.('dsh-pet-mate: host scaffold loaded')

  // Placeholder: the real implementation will claim only the selected
  // session's approvals. Delegating keeps existing behavior intact.
  ctx.on?.('approval/request', (_request, next) => next(), true)
}
