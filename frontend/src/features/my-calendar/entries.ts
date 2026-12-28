import type { MyEntry, MyEntryInput, Repeat } from './types'

export const repeatLabels: Record<Repeat, string> = {
  None: 'Does not repeat',
  Daily: 'Every day',
  Weekly: 'Every week',
  Monthly: 'Every month',
  Yearly: 'Every year',
}

const usualDaysBefore = [0, 1, 2, 3, 7]
const daysBeforeLabel = (days: number) =>
  days === 0 ? 'On the day' : days === 1 ? '1 day before' : days % 7 === 0 ? `${days / 7} week${days === 7 ? '' : 's'} before` : `${days} days before`

/** The choices of `Remind me`; `days` is among them even when it is an unusual number set in System Config. */
export const daysBeforeOptions = (days: number) =>
  [...new Set([...usualDaysBefore, days])].sort((a, b) => a - b).map((value) => ({ value, label: daysBeforeLabel(value) }))

export const inputOf = ({ kind, title, details, firstDate, time, daysBefore, repeat, until }: MyEntry): MyEntryInput => ({
  kind,
  title,
  details,
  date: firstDate,
  time,
  daysBefore,
  repeat,
  until,
})

/** Repeating ones cannot be moved a date at a time, and a reminder that has passed is done. */
export const canDrag = (entry: MyEntry, today: string) => entry.repeat === 'None' && (entry.kind === 'Note' || entry.date >= today)

/** Why an entry cannot be dropped on a day, or null. */
export const dropProblem = (entry: MyEntry, to: string, today: string) => (entry.kind === 'Reminder' && to < today ? 'This day has passed' : null)
