import { noteFor } from './notes'
import type { Calendar, CalendarDay, Plan } from './types'

export interface DayPerson {
  id: string
  name: string
  mine: boolean
  /** `new` and `removed` appear only while a plan is previewed. */
  state: 'kept' | 'new' | 'removed'
  /** How they came to be here, when they were moved by hand. */
  note: string | null
}

export interface DayView {
  people: DayPerson[]
  /** Names of those with a planned day off; empty for someone who may only view. */
  off: string[]
  /** Names of those who suddenly could not come; empty in the same case. */
  leave: string[]
  isMine: boolean
  /** How many there are against how many are needed; null where that is not worth saying (see `dayView`). */
  count: { text: string; status: 'short' | 'full' | 'over' } | null
}

/**
 * What one day shows. The count is for today and later days. A weekend or holiday with nobody on it is not short, so it has no count
 * unless the plan on screen meant to fill it.
 */
export function dayView(day: CalendarDay, calendar: Calendar, meId: string | undefined, plan: Plan | null): DayView {
  const removed = new Set(plan?.removed.filter((p) => p.date === day.date).map((p) => p.userId))
  const people: DayPerson[] = [
    ...day.people.map((p) => ({
      id: p.userId,
      name: p.name,
      mine: p.userId === meId,
      state: removed.has(p.userId) ? ('removed' as const) : ('kept' as const),
      note: noteFor(calendar, day.date, p.userId),
    })),
    ...(plan?.added ?? [])
      .filter((p) => p.date === day.date)
      .map((p) => ({ id: p.userId, name: p.name, mine: p.userId === meId, state: 'new' as const, note: null })),
  ]
  const present = people.filter((p) => p.state !== 'removed').length
  const needed = calendar.membersPerDay
  const expected = !day.isWeekend && !day.holiday
  const plannedShort = plan?.shortDays.some((s) => s.date === day.date) ?? false
  const names = new Map(calendar.members.map((m) => [m.userId, m.name]))
  const named = (ids: string[]) => ids.map((id) => names.get(id) ?? 'Someone').sort((a, b) => a.localeCompare(b))
  const onLeave = day.onLeave ?? []
  return {
    people,
    off: named((day.daysOff ?? []).filter((id) => !onLeave.includes(id))),
    leave: named(onLeave),
    isMine: people.some((p) => p.mine && p.state !== 'removed'),
    count:
      day.date >= calendar.today && (present > 0 || expected || plannedShort)
        ? { text: `${present} of ${needed}`, status: present < needed ? 'short' : present > needed ? 'over' : 'full' }
        : null,
  }
}

/** Whether the person looking may open the day to change it. A plan on screen has to be saved or discarded first. */
export const canOpen = (day: CalendarDay, calendar: Calendar, plan: Plan | null): boolean =>
  calendar.canManage && plan === null && day.date <= calendar.lastDay

/** The class names a day's box carries in the grid and in the list. */
export const dayClass = (day: CalendarDay, calendar: Calendar, isMine: boolean, base: string): string =>
  [
    base,
    (day.isWeekend || day.holiday) && 'cal-day--special',
    day.date < calendar.today && 'cal-day--past',
    day.date === calendar.today && 'cal-day--today',
    isMine && 'cal-day--mine',
  ]
    .filter(Boolean)
    .join(' ')
