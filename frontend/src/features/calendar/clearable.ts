import type { Calendar } from './types'

/** What clearing the month would remove: everyone on the days after today. */
export function clearable(calendar: Calendar) {
  const days = calendar.days.filter((day) => day.date > calendar.today && day.people.length > 0)
  const people = days.flatMap((day) => day.people)
  return { assignments: people.length, days: days.length, byHand: people.filter((person) => person.source === 'Manual').length }
}
