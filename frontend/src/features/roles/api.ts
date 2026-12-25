import { api } from '@/shared/api/client'
import type { RoleUpdate, RolesMatrix } from './types'

const role = (name: string) => `/admin/roles/${encodeURIComponent(name)}`

export const rolesApi = {
  roles: () => api<RolesMatrix>('/admin/roles'),
  updateRoles: (roles: RoleUpdate[]) => api<RolesMatrix>('/admin/roles', { method: 'PUT', body: { roles } }),
  createRole: (name: string) => api<RolesMatrix>('/admin/roles', { method: 'POST', body: { name } }),
  deleteRole: (name: string) => api<RolesMatrix>(role(name), { method: 'DELETE' }),
}
