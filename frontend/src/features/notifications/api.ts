import { api } from '@/shared/api/client'
import type { NotificationKey, Notifications, ReminderKey } from './types'

export const notificationsApi = {
  get: () => api<Notifications>('/notifications'),
  markRead: ({ teamId, month }: NotificationKey) => api<void>('/notifications/read', { method: 'POST', body: { teamId, month } }),
  markReminderRead: ({ entryId, date }: ReminderKey) => api<void>('/notifications/reminders/read', { method: 'POST', body: { entryId, date } }),
  markAllRead: () => api<void>('/notifications/read-all', { method: 'POST' }),
}
