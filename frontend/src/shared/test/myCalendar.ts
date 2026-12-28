import type { MyEntry, MyMonth } from '@/features/my-calendar'

export function myEntry(overrides: Partial<MyEntry> = {}): MyEntry {
  const date = overrides.date ?? '2027-01-15'
  return { id: 'e1', kind: 'Reminder', title: 'Send report', details: null, date, firstDate: date, time: null, daysBefore: 1, repeat: 'None', until: null, ...overrides }
}

/** January 2027 as its owner sees it on Monday the 11th: assigned to Alpha on the 12th, off on the 18th, and a holiday on the 25th. */
export function myMonth(overrides: Partial<MyMonth> = {}): MyMonth {
  return {
    month: '2027-01',
    today: '2027-01-11',
    defaultDaysBefore: 1,
    days: Array.from({ length: 31 }, (_, index) => {
      const day = index + 1
      const weekday = new Date(Date.UTC(2027, 0, day)).getUTCDay()
      return {
        date: `2027-01-${String(day).padStart(2, '0')}`,
        isWeekend: weekday === 0 || weekday === 6,
        holiday: day === 25 ? 'Founders Day' : null,
        teamName: day === 12 ? 'Alpha' : null,
        dayOff: day === 18,
      }
    }),
    entries: [],
    ...overrides,
  }
}
