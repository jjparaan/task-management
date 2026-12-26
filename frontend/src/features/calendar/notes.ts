import type { Calendar, MoveNote } from './types'
import { formatDateOnly } from '@/shared/lib/format'

/** The moves noted on a day, from it or to it, newest first. */
export const notesOn = (calendar: Calendar, date: string): MoveNote[] => (calendar.notes ?? []).filter((note) => note.from === date || note.to === date).reverse()

/** What happened, as seen from one of the two days. */
export function noteText({ name, swapName, from, to }: MoveNote, date: string): string {
  if (!swapName) return date === to ? `${name} moved here from ${formatDateOnly(from)}.` : `${name} moved to ${formatDateOnly(to)}.`
  const [came, left, other] = date === to ? [name, swapName, from] : [swapName, name, to]
  return `${came} took the place of ${left}, who moved to ${formatDateOnly(other)}.`
}

/** How someone came to be on a day, in one line; null when they were not moved there. */
export function noteFor(calendar: Calendar, date: string, userId: string): string | null {
  const note = notesOn(calendar, date).find((n) => (n.userId === userId && n.to === date) || (n.swapWith === userId && n.from === date))
  if (!note) return null
  const moved = `Moved from ${formatDateOnly(note.to === date ? note.from : note.to)}`
  return note.reason ? `${moved}: ${note.reason}` : moved
}
