import { ApiError } from '@/shared/api/client'
import { firstError } from '@/shared/components/Field'

export interface SplitErrors {
  /** Server field errors, keyed like the API (camelCase). */
  fieldErrors: Record<string, string[]>
  /** A message for a form-level role="alert", or null when every problem is shown next to a field. */
  formMessage: string | null
}

/**
 * Sorts a failed save into inline field errors and a form-level message so a failure is never silent:
 * a 400 whose keys the form does not render (unmapped keys such as "request", empty errors) and any
 * non-400 failure (network, 5xx) all produce a form-level message.
 */
export function splitErrors(error: unknown, renderedKeys: string[], fallback: string): SplitErrors {
  if (!(error instanceof ApiError) || error.status !== 400) return { fieldErrors: {}, formMessage: fallback }

  const hasRendered = renderedKeys.some((key) => firstError(error.errors, key))
  const unrendered = Object.entries(error.errors)
    .filter(([key]) => !renderedKeys.includes(key))
    .flatMap(([, messages]) => messages)[0]
  return { fieldErrors: error.errors, formMessage: unrendered ?? (hasRendered ? null : fallback) }
}
