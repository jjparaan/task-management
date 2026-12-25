import type { PermissionKey } from './types'

/** A sidebar heading that folds related modules away. Its modules must sit next to each other in `modulePaths`. */
export type ModuleGroup = 'Administration'

export interface ModuleLink {
  permission: PermissionKey
  path: string
  label: string
  group?: ModuleGroup
}

/** Where each permission's module lives and what its sidebar link says, in menu order (also the order a signed-in user is sent to their first screen). */
export const modulePaths: ModuleLink[] = [
  { permission: 'calendar_view', path: '/calendar', label: 'Calendar' },
  { permission: 'teams', path: '/teams', label: 'Teams', group: 'Administration' },
  { permission: 'holidays', path: '/holidays', label: 'Holidays', group: 'Administration' },
  { permission: 'users', path: '/users', label: 'Users', group: 'Administration' },
  { permission: 'system_config', path: '/system-config', label: 'System Config', group: 'Administration' },
  { permission: 'roles', path: '/roles', label: 'Roles', group: 'Administration' },
  { permission: 'audit', path: '/audit', label: 'Audit log', group: 'Administration' },
]

export const LOGIN_PATH = '/login'
/** Where a user with no module at all is sent (inside the app's layout, so Sign out still works). */
export const NO_ACCESS_PATH = '/no-access'

const isUnder = (path: string, prefix: string) => path === prefix || path.startsWith(`${prefix}/`)

/** The module a path belongs to, or undefined for a page outside the modules. */
export const moduleOf = (path: string): ModuleLink | undefined => modulePaths.find((m) => isUnder(path, m.path))

/** True when `path` is a module's page that a user holding these permissions may open. */
export function canOpenPath(path: string, permissions: PermissionKey[]): boolean {
  const module = moduleOf(path.split('?')[0])
  return module !== undefined && permissions.includes(module.permission)
}

/** Where a signed-in user lands: the first module they hold, in menu order, or the no-access page when they hold none. */
export function homePath(permissions: PermissionKey[]): string {
  return modulePaths.find((m) => permissions.includes(m.permission))?.path ?? NO_ACCESS_PATH
}
