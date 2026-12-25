import { api } from '@/shared/api/client'
import type { Paged } from '@/shared/api/types'
import type { AuditEntry, AuditFilters } from './types'

/** From and To are calendar days (yyyy-MM-dd); the server reads them as Philippine days, both inclusive. Page size is the server's default (25). */
export type AuditParams = { from?: string; to?: string; actorId?: string; role?: string; area?: string; search?: string; page?: number; sort?: string; dir?: string }

// The log is read-only: there is no write call anywhere in this slice.
export const adminAuditApi = {
  list: (params: AuditParams) => api<Paged<AuditEntry>>('/admin/audit', { query: params }),
  filters: () => api<AuditFilters>('/admin/audit/filters'),
}
