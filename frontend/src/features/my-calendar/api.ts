import type { MyEntryInput, MyMonth } from './types'
import { api } from '@/shared/api/client'

/** Under 'calendar', so a change in the Scheduler refreshes this calendar, and a change here refreshes the bell. */
export const CALENDAR_KEY = ['calendar']
export const myMonthKey = (month: string) => [...CALENDAR_KEY, 'mine', month]

export const myCalendarApi = {
  month: (month: string) => api<MyMonth>('/my-calendar', { query: { month } }),
  save: (id: string | null, input: MyEntryInput) =>
    api<{ id: string }>(id ? `/my-calendar/entries/${id}` : '/my-calendar/entries', { method: id ? 'PUT' : 'POST', body: input }),
  /** One date of a repeating reminder, or the whole entry without `date`. */
  remove: (id: string, date?: string) => api<void>(`/my-calendar/entries/${id}`, { method: 'DELETE', query: { date } }),
}
