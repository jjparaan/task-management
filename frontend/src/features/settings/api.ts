import { api } from '@/shared/api/client'
import type { CreateSettingInput, SettingUpdate, SystemSetting } from './types'

export const settingsApi = {
  // No delete: settings can be added and edited, never removed.
  settings: () => api<SystemSetting[]>('/admin/settings'),
  createSetting: (input: CreateSettingInput) => api<SystemSetting>('/admin/settings', { method: 'POST', body: input }),
  updateSettings: (items: SettingUpdate[]) => api<SystemSetting[]>('/admin/settings', { method: 'PUT', body: { items } }),
}
