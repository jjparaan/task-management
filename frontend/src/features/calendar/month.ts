export const WEEKDAYS = ['Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday', 'Sunday']

const label = new Intl.DateTimeFormat('en-US', { month: 'long', year: 'numeric', timeZone: 'UTC' })
const firstDay = (month: string) => new Date(`${month}-01T00:00:00Z`)

/** The days (yyyy-MM-dd) of a month (yyyy-MM) in whole weeks, Monday first; null where a week reaches into another month. */
export function monthGrid(month: string): (string | null)[] {
  const first = firstDay(month)
  const days = new Date(Date.UTC(first.getUTCFullYear(), first.getUTCMonth() + 1, 0)).getUTCDate()
  const leading = (first.getUTCDay() + 6) % 7
  const cells: (string | null)[] = Array.from({ length: leading }, () => null)
  for (let day = 1; day <= days; day++) cells.push(`${month}-${String(day).padStart(2, '0')}`)
  while (cells.length % 7 !== 0) cells.push(null)
  return cells
}

export function addMonths(month: string, count: number): string {
  const date = firstDay(month)
  date.setUTCMonth(date.getUTCMonth() + count)
  return date.toISOString().slice(0, 7)
}

/** "January 2027" */
export const monthLabel = (month: string): string => label.format(firstDay(month))

/** Whether text from the address is a month this app can show. */
export const isMonth = (text: string | null): text is string => /^20\d\d-(0[1-9]|1[0-2])$/.test(text ?? '')

/** Runs of consecutive days, e.g. 4, 5, 6, 9 becomes 4 to 6 and 9 to 9. `days` must be in order. */
export function dayRuns(days: string[]): { from: string; to: string }[] {
  const runs: { from: string; to: string }[] = []
  for (const day of days) {
    const last = runs[runs.length - 1]
    if (last && Date.parse(day) - Date.parse(last.to) === 86_400_000) last.to = day
    else runs.push({ from: day, to: day })
  }
  return runs
}
