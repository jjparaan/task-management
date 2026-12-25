import { api } from '@/shared/api/client'
import type { NotificationKey, Notifications } from './types'

export const notificationsApi = {
  get: () => api<Notifications>('/notifications'),
  markRead: ({ teamId, month }: NotificationKey) => api<void>('/notifications/read', { method: 'POST', body: { teamId, month } }),
  markAllRead: () => api<void>('/notifications/read-all', { method: 'POST' }),
}
