import type { AuditEntry, AuditFilters } from '@/features/audit'
import type { RolesMatrix } from '@/features/roles'
import type { SystemSetting } from '@/features/settings'
import type { Paged } from '@/shared/api/types'
import { allPermissions, defaultPermissions } from './auth'

export function paged<T>(items: T[], overrides: Partial<Paged<T>> = {}): Paged<T> {
  return { items, total: items.length, page: 1, pageSize: 12, ...overrides }
}

export function systemSetting(overrides: Partial<SystemSetting> = {}): SystemSetting {
  return {
    id: '00000000-0000-4000-8000-0000000000d1',
    name: 'audit_page_size',
    value: '20',
    remarks: 'Entries per page.',
    modifiedOn: '2026-12-04T07:45:00Z',
    ...overrides,
  }
}

/** Three built-in-style settings in the order the API returns them (by name). */
export function systemSettings(): SystemSetting[] {
  return [
    systemSetting({ id: 's1', name: 'audit_page_size', value: '20', remarks: 'Entries per page.' }),
    systemSetting({ id: 's2', name: 'scheduler_fairness_months', value: '10', remarks: 'Months looked back.', modifiedOn: '2026-12-05T01:00:00Z' }),
    systemSetting({ id: 's3', name: 'scheduler_members_per_day', value: '200', remarks: null, modifiedOn: '2026-12-06T09:30:00Z' }),
  ]
}

/** An access matrix as the API returns it: SuperAdmin first, then the built-in roles. Member has been given Teams and Holidays. */
export function rolesMatrix(): RolesMatrix {
  const open = { superAdminOnly: false, pmOrAbove: false }
  return {
    permissions: [
      { key: 'calendar_view', label: 'Scheduler', description: 'See the schedule of your own team and of teams you lead.', ...open },
      { key: 'calendar_manage', label: 'Manage Scheduler', description: 'Assign people, auto-assign and record days off in teams you lead. Includes Scheduler.', ...open },
      { key: 'all_teams', label: 'All teams', description: 'Use the two Scheduler permissions on every team, not only your own.', ...open },
      { key: 'teams', label: 'Teams', description: 'Create teams and choose their leads and members.', ...open },
      { key: 'holidays', label: 'Holidays', description: 'The holiday list the Scheduler and My Calendar use.', ...open },
      { key: 'users', label: 'Users', description: 'Accounts, their roles and passwords.', ...open, pmOrAbove: true },
      { key: 'system_config', label: 'System Config', description: 'System settings, such as members per day.', ...open, superAdminOnly: true },
      { key: 'roles', label: 'Roles', description: 'Which modules each role can open.', ...open, superAdminOnly: true },
      { key: 'audit', label: 'Audit log', description: 'Who did what, and when.', ...open },
    ],
    roles: [
      { name: 'SuperAdmin', locked: true, builtIn: true, permissions: allPermissions, userCount: 1 },
      { name: 'PM', locked: false, builtIn: true, permissions: defaultPermissions.PM, userCount: 1 },
      { name: 'Lead', locked: false, builtIn: true, permissions: defaultPermissions.Lead, userCount: 3 },
      { name: 'Member', locked: false, builtIn: true, permissions: ['teams', 'holidays'], userCount: 1 },
    ],
  }
}

/** A custom role as the API lists it: no modules ticked unless given. */
export function customRole(name: string, overrides: Partial<RolesMatrix['roles'][number]> = {}): RolesMatrix['roles'][number] {
  return { name, locked: false, builtIn: false, permissions: [], userCount: 0, ...overrides }
}

/** An audit entry as the API returns it: a team edit by the PM, no details beyond one change unless given. */
export function auditEntry(overrides: Partial<AuditEntry> = {}): AuditEntry {
  return {
    id: 'e1',
    at: '2026-12-18T02:30:00Z',
    actorId: 'u1',
    actorName: 'Test PM',
    area: 'Teams',
    action: 'team.updated',
    summary: 'Edited team Alpha',
    targetType: 'Team',
    targetId: '00000000-0000-4000-8000-0000000000a1',
    targetLabel: 'Alpha',
    changes: [],
    username: null,
    ipAddress: null,
    ...overrides,
  }
}

/** What the audit filters offer: two people and the seven areas, in the server's order. */
export function auditFilters(overrides: Partial<AuditFilters> = {}): AuditFilters {
  return {
    actors: [
      { id: 'u1', name: 'Test PM', roles: ['PM'] },
      { id: 'u2', name: 'Sam Santos', roles: ['Lead'] },
    ],
    roles: ['PM', 'Lead'],
    areas: ['Calendar', 'Teams', 'Holidays', 'Users', 'Roles', 'Settings', 'SignIn'],
    ...overrides,
  }
}
