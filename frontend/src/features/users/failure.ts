import { ApiError } from '@/shared/api/client'
import { splitErrors } from '@/shared/lib/formErrors'
import type { SplitErrors } from '@/shared/lib/formErrors'

const refusals: Record<number, string> = {
  403: 'You are not allowed to change this account.',
  404: 'This user no longer exists.',
  409: 'That change is not allowed.',
}

/**
 * Turns a failed save into field errors plus a form-level message. A 400 is split by `splitErrors`. A 403 or 409 shows the
 * server's explanation (the ProblemDetails title, which is the error's message) when it sent one, so the person learns which
 * rule they hit; a refusal without a body, and a 404, get a plain sentence.
 */
export function describeFailure(error: unknown, renderedKeys: string[], fallback: string): SplitErrors {
  if (error instanceof ApiError && error.status in refusals) {
    const explained = (error.status === 403 || error.status === 409) && !error.message.startsWith('Request failed')
    return { fieldErrors: {}, formMessage: explained ? error.message : refusals[error.status] }
  }
  return splitErrors(error, renderedKeys, fallback)
}
