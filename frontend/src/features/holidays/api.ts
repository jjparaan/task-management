import { api } from '@/shared/api/client'
import type { Holiday, HolidayInput, UsualHoliday } from './types'

export const HOLIDAYS_KEY = ['admin', 'holidays']

export const holidaysApi = {
  holidays: (year: number) => api<Holiday[]>('/admin/holidays', { query: { year } }),
  usual: (year: number) => api<UsualHoliday[]>('/admin/holidays/usual', { query: { year } }),
  save: (id: string | null, input: HolidayInput) =>
    id ? api<Holiday>(`/admin/holidays/${id}`, { method: 'PUT', body: input }) : api<Holiday>('/admin/holidays', { method: 'POST', body: input }),
  addAll: (holidays: HolidayInput[]) => api<{ added: number; skipped: number }>('/admin/holidays/bulk', { method: 'POST', body: { holidays } }),
  remove: (id: string) => api<void>(`/admin/holidays/${id}`, { method: 'DELETE' }),
}
