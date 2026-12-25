import { describe, expect, it } from 'vitest'
import { describeFailure } from './failure'
import { ApiError } from '@/shared/api/client'

describe('describeFailure', () => {
  it("shows the server's explanation of a 403 or 409 (the problem title)", () => {
    for (const status of [403, 409]) {
      expect(describeFailure(new ApiError(status, 'You cannot change your own account here.'), ['fullName'], 'x').formMessage).toBe(
        'You cannot change your own account here.',
      )
    }
  })

  it('falls back to a plain sentence when the refusal carries no explanation, and for a 404', () => {
    expect(describeFailure(new ApiError(403, 'Request failed (403)'), ['fullName'], 'x').formMessage).toBe(
      'You are not allowed to change this account.',
    )
    expect(describeFailure(new ApiError(409, 'Request failed (409)'), ['fullName'], 'x').formMessage).toBe('That change is not allowed.')
    expect(describeFailure(new ApiError(404, 'Not Found'), ['fullName'], 'x').formMessage).toBe('This user no longer exists.')
  })

  it('keeps field errors for a 400 and reports anything else with the fallback', () => {
    const fields = describeFailure(new ApiError(400, 'Invalid', { fullName: ['Required.'] }), ['fullName'], 'x')
    expect(fields.fieldErrors).toEqual({ fullName: ['Required.'] })
    expect(fields.formMessage).toBeNull()
    expect(describeFailure(new TypeError('Failed to fetch'), ['fullName'], 'Could not save.').formMessage).toBe('Could not save.')
  })
})
