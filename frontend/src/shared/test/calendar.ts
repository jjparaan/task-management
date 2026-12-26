import type { Calendar, CalendarTeam, Plan } from '@/features/calendar'

const pad = (day: number) => String(day).padStart(2, '0')

/**
 * January 2027 of team Alpha, seen on Monday the 11th: Ana (u1, the signed-in user of `signedIn`), Ben and Cara. Two people a day are
 * needed. The 12th is full, the 13th is one short, the 14th has one too many, Ben is off on the 15th and 18th to 19th, and the 25th is
 * a holiday.
 */
export function calendar(overrides: Partial<Calendar> = {}): Calendar {
  const canManage = overrides.canManage ?? true
  const names: Record<string, string> = { u1: 'Ana Cruz', u2: 'Ben Diaz', u3: 'Cara Lim' }
  const assigned: Record<number, string[]> = { 5: ['u1'], 12: ['u1', 'u2'], 13: ['u3'], 14: ['u1', 'u2', 'u3'] }
  const off: Record<number, string[]> = { 15: ['u2'], 18: ['u2'], 19: ['u2'] }
  return {
    teamId: 't1',
    teamName: 'Alpha',
    month: '2027-01',
    today: '2027-01-11',
    lastDay: '2027-07-31',
    canManage,
    membersPerDay: 2,
    days: Array.from({ length: 31 }, (_, index) => {
      const day = index + 1
      const weekday = new Date(Date.UTC(2027, 0, day)).getUTCDay()
      return {
        date: `2027-01-${pad(day)}`,
        isWeekend: weekday === 0 || weekday === 6,
        holiday: day === 25 ? 'Founders Day' : null,
        people: (assigned[day] ?? []).map((userId) => ({ userId, name: names[userId], source: 'Manual' as const })),
        daysOff: canManage ? (off[day] ?? []) : null,
        onLeave: canManage ? [] : null,
      }
    }),
    members: [
      { userId: 'u1', name: 'Ana Cruz', canAssign: true, days: 3, specialDays: 0 },
      { userId: 'u2', name: 'Ben Diaz', canAssign: true, days: 2, specialDays: 0 },
      { userId: 'u3', name: 'Cara Lim', canAssign: true, days: 2, specialDays: 0 },
    ],
    notes: canManage ? [] : null,
    ...overrides,
  }
}

export function calendarTeam(overrides: Partial<CalendarTeam> = {}): CalendarTeam {
  return { id: 't1', name: 'Alpha', canManage: true, isMine: true, ...overrides }
}

/** Puts Ana with Cara on the 13th, takes Ben off the 12th, and cannot fill the 15th. */
export function plan(overrides: Partial<Plan> = {}): Plan {
  return {
    fingerprint: 'fp-1',
    added: [{ date: '2027-01-13', userId: 'u1', name: 'Ana Cruz' }],
    removed: [{ date: '2027-01-12', userId: 'u2', name: 'Ben Diaz' }],
    shortDays: [{ date: '2027-01-15', assigned: 1, needed: 2 }],
    totals: [
      { userId: 'u1', name: 'Ana Cruz', daysBefore: 3, days: 4, specialDays: 0 },
      { userId: 'u2', name: 'Ben Diaz', daysBefore: 2, days: 1, specialDays: 0 },
      { userId: 'u3', name: 'Cara Lim', daysBefore: 2, days: 2, specialDays: 0 },
    ],
    ...overrides,
  }
}
