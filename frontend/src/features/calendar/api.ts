import { api } from '@/shared/api/client'
import type { AutoAssignOptions, Calendar, CalendarTeam, DaysOffInput, LeaveDay, Plan, UnexpectedLeaveInput } from './types'

/** Every calendar query starts with this key, so a change anywhere (a team, a holiday, a setting) can refresh them all. */
export const CALENDAR_KEY = ['calendar']
export const calendarKey = (teamId: string | undefined, month: string) => [...CALENDAR_KEY, teamId, month]

export const calendarApi = {
  teams: () => api<CalendarTeam[]>('/calendar/teams'),
  month: (teamId: string, month: string) => api<Calendar>(`/calendar/${teamId}`, { query: { month } }),
  saveDay: (teamId: string, date: string, userIds: string[], expectedUserIds: string[]) =>
    api<void>(`/calendar/${teamId}/days/${date}`, { method: 'PUT', body: { userIds, expectedUserIds } }),
  addDaysOff: (teamId: string, input: DaysOffInput) => api<{ days: number }>(`/calendar/${teamId}/days-off`, { method: 'POST', body: input }),
  removeDaysOff: (teamId: string, userId: string, from: string, to: string) =>
    api<{ days: number }>(`/calendar/${teamId}/days-off`, { method: 'DELETE', query: { userId, from, to } }),
  leaveCover: (teamId: string, userId: string, from: string, to: string) =>
    api<LeaveDay[]>(`/calendar/${teamId}/unexpected-leave`, { query: { userId, from, to } }),
  addUnexpectedLeave: (teamId: string, input: UnexpectedLeaveInput) =>
    api<{ days: number; covered: number }>(`/calendar/${teamId}/unexpected-leave`, { method: 'POST', body: input }),
  preview: (teamId: string, options: AutoAssignOptions) => api<Plan>(`/calendar/${teamId}/auto-assign/preview`, { method: 'POST', body: options }),
  savePlan: (teamId: string, options: AutoAssignOptions, fingerprint: string) =>
    api<{ added: number; removed: number }>(`/calendar/${teamId}/auto-assign`, { method: 'POST', body: { ...options, fingerprint } }),
  clearMonth: (teamId: string, month: string, expected: number) =>
    api<{ removed: number }>(`/calendar/${teamId}/clear`, { method: 'POST', body: { month, expected } }),
}
