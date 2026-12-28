import type { Me, PermissionKey, Role } from '@/features/auth'

export const allPermissions: PermissionKey[] = ['calendar_view', 'calendar_manage', 'all_teams', 'teams', 'holidays', 'users', 'system_config', 'roles', 'audit']

/** What each role holds out of the box (the server's default grants; SuperAdmin holds everything). */
export const defaultPermissions: Record<Role, PermissionKey[]> = {
  SuperAdmin: allPermissions,
  PM: ['calendar_view', 'calendar_manage', 'all_teams', 'teams', 'holidays', 'users', 'audit'],
  Lead: ['calendar_view', 'calendar_manage'],
  Member: ['calendar_view'],
}

/**
 * Pretends a user with the given role is signed in: stores a token and returns the routes every signed-in page needs for mockApi.
 * `permissions` defaults to the role's default grants; pass a list to model a changed (or emptied) role.
 */
export function signedIn(role: Role, fullName = `Test ${role}`, permissions: PermissionKey[] = defaultPermissions[role]) {
  localStorage.setItem('tm.token', 'test-token')
  return {
    'GET /api/auth/me': (): Me => ({
      id: 'u1',
      username: role.toLowerCase(),
      fullName,
      roles: [role],
      permissions,
    }),
    // The bell in the top bar asks on every page.
    'GET /api/notifications': () => ({ items: [], reminders: [], unreadCount: 0, totalCount: 0 }),
  }
}
