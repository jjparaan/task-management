import { ApiError } from '@/shared/api/client'
import { splitErrors } from './formErrors'
import type { SplitErrors } from './formErrors'

/**
 * Turns a failed save into field errors plus a message for the form. A refusal (403 or 409) shows the server's own sentence, which
 * says which rule was hit; a 404 means the thing is gone; a 400 is split by field.
 */
export function saveFailure(error: unknown, renderedKeys: string[], fallback: string): SplitErrors {
  if (error instanceof ApiError) {
    const explained = (error.status === 403 || error.status === 409) && !error.message.startsWith('Request failed')
    if (explained) return { fieldErrors: {}, formMessage: error.message }
    if (error.status === 404) return { fieldErrors: {}, formMessage: 'This no longer exists. Refresh the page.' }
  }
  return splitErrors(error, renderedKeys, fallback)
}
