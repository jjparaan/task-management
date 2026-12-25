import { describe, expect, it } from 'vitest'
import { matches } from './matches'

describe('matches', () => {
  it('ignores case and outer spaces, and lets an empty filter through', () => {
    expect(matches('Olivia Owner', ' OWN ')).toBe(true)
    expect(matches('Olivia Owner', 'staff')).toBe(false)
    expect(matches(null, '  ')).toBe(true)
    expect(matches(null, 'a')).toBe(false)
  })
})
