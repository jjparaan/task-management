const dateTime = new Intl.DateTimeFormat('en-PH', { dateStyle: 'medium', timeStyle: 'short' })

// Date and time in the viewer's own locale and time zone, e.g. "4 Dec 2026, 3:45 PM" for en-PH.
const localDateTime = new Intl.DateTimeFormat(undefined, {
  day: 'numeric',
  month: 'short',
  year: 'numeric',
  hour: 'numeric',
  minute: '2-digit',
})

export const formatDateTime = (iso: string): string => dateTime.format(new Date(iso))
export const formatLocalDateTime = (iso: string): string => localDateTime.format(new Date(iso))

// A calendar date with no time of day (yyyy-MM-dd). Read as UTC and formatted as UTC so it never shifts a day.
const dateOnly = new Intl.DateTimeFormat('en-US', { weekday: 'short', month: 'short', day: 'numeric', timeZone: 'UTC' })
const dayOfYear = new Intl.DateTimeFormat('en-US', { day: 'numeric', month: 'short', year: 'numeric', timeZone: 'UTC' })
const manilaToday = new Intl.DateTimeFormat('en-US', { timeZone: 'Asia/Manila', year: 'numeric', month: '2-digit', day: '2-digit' })

/** A yyyy-MM-dd calendar date as e.g. "Mon, Dec 21". */
export const formatDateOnly = (isoDate: string): string => dateOnly.format(new Date(`${isoDate}T00:00:00Z`))

/** A yyyy-MM-dd calendar date with its year, e.g. "Dec 21, 2026". */
export const formatDate = (isoDate: string): string => dayOfYear.format(new Date(`${isoDate}T00:00:00Z`))

const fullDay = new Intl.DateTimeFormat('en-US', { weekday: 'short', month: 'short', day: 'numeric', year: 'numeric', timeZone: 'UTC' })
const weekday = new Intl.DateTimeFormat('en-US', { weekday: 'long', timeZone: 'UTC' })

/** A yyyy-MM-dd calendar date in full, e.g. "Mon, Jan 4, 2027". */
export const formatDay = (isoDate: string): string => fullDay.format(new Date(`${isoDate}T00:00:00Z`))

/** The weekday of a yyyy-MM-dd calendar date, e.g. "Monday". */
export const formatWeekday = (isoDate: string): string => weekday.format(new Date(`${isoDate}T00:00:00Z`))

const clock = new Intl.DateTimeFormat('en-US', { hour: 'numeric', minute: '2-digit', timeZone: 'UTC' })

/** A time of day (HH:mm), e.g. "3:00 PM". */
export const formatTime = (time: string): string => clock.format(new Date(`2000-01-01T${time}:00Z`)).replace(/\s/, ' ')

const monthOfYear = new Intl.DateTimeFormat('en-US', { month: 'long', year: 'numeric', timeZone: 'UTC' })

/** A yyyy-MM month, e.g. "January 2027". */
export const formatMonth = (month: string): string => monthOfYear.format(new Date(`${month}-01T00:00:00Z`))

/** Today's calendar day in the Philippines as yyyy-MM-dd, whatever the viewer's own time zone is. */
export function todayInManila(): string {
  const parts = manilaToday.formatToParts(new Date())
  const part = (type: 'year' | 'month' | 'day') => parts.find((p) => p.type === type)?.value ?? ''
  return `${part('year')}-${part('month')}-${part('day')}`
}
