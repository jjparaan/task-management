/** One field of an entry that changed: the text before and after, null when there was no value. */
export interface AuditChange {
  field: string
  before: string | null
  after: string | null
}

/** One line of the audit log, as `GET /api/admin/audit` returns it. `username` and `ipAddress` are set on sign-in entries only. */
export interface AuditEntry {
  id: string
  at: string
  actorId: string | null
  actorName: string | null
  area: string
  action: string
  summary: string
  targetType: string | null
  targetId: string | null
  targetLabel: string | null
  changes: AuditChange[]
  username: string | null
  ipAddress: string | null
}

/** What the filters offer: every account that appears in the log with the role(s) it holds now, those roles, and the areas. */
export interface AuditFilters {
  actors: { id: string; name: string; roles: string[] }[]
  roles: string[]
  areas: string[]
}
