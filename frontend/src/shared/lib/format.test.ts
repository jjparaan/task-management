import { afterEach, describe, expect, it, vi } from 'vitest'
import { formatDate, formatDateOnly, formatDateTime, formatDay, formatWeekday, todayInManila } from './format'

describe('format', () => {
  it('formats a calendar date without shifting it across time zones', () => {
    expect(formatDateOnly('2026-12-21')).toBe('Mon, Dec 21')
    expect(formatDateOnly('2026-01-01')).toBe('Thu, Jan 1')
  })

  it('formats a date with its year, without shifting it across time zones', () => {
    expect(formatDate('2027-01-10')).toBe('Jan 10, 2027')
    expect(formatDate('2028-01-10')).not.toBe(formatDate('2027-01-10'))
    expect(formatDate('2026-12-31')).toBe('Dec 31, 2026')
    expect(formatDate('2027-01-01')).toBe('Jan 1, 2027')
  })

  describe('Manila calendar day', () => {
    afterEach(() => vi.useRealTimers())

    it('gives today in Manila as yyyy-MM-dd, ahead of UTC late in the day', () => {
      expect(todayInManila()).toMatch(/^\d{4}-\d{2}-\d{2}$/)
      vi.useFakeTimers({ toFake: ['Date'] })
      vi.setSystemTime(new Date('2026-12-16T15:59:00Z')) // 23:59 in Manila
      expect(todayInManila()).toBe('2026-12-16')
      vi.setSystemTime(new Date('2026-12-16T16:00:00Z')) // midnight in Manila
      expect(todayInManila()).toBe('2026-12-17')
      vi.setSystemTime(new Date('2027-01-01T00:30:00Z'))
      expect(todayInManila()).toBe('2027-01-01')
    })
  })

  it('formats a day in full, and its weekday', () => {
    expect(formatDay('2027-01-04')).toBe('Mon, Jan 4, 2027')
    expect(formatWeekday('2027-01-04')).toBe('Monday')
  })

  it('formats timestamps', () => {
    expect(formatDateTime('2026-03-05T08:30:00Z')).toMatch(/2026/)
  })
})
