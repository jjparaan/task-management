import { api } from '@/shared/api/client'
import type { LoginResponse, Me } from './types'

export const authApi = {
  login: (username: string, password: string) =>
    api<LoginResponse>('/auth/login', { method: 'POST', body: { username, password } }),
  me: () => api<Me>('/auth/me'),
}
