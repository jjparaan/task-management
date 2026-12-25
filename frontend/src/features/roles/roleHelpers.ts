import type { PermissionKey } from '@/features/auth'
import type { PermissionInfo, RoleAccess } from './types'

export const plural = (count: number, one: string, many: string) => `${count} ${count === 1 ? one : many}`
export const usersLabel = (count: number) => plural(count, 'user', 'users')

/** Role names may contain spaces, which an id cannot, so ids follow the role's place in the list. They only link elements on this page. */
export const roleDomId = (index: number) => `role-${index}`
export const errorId = (index: number) => `${roleDomId(index)}-error`
/** The note shown while unsaved edits keep Add and Delete disabled. */
export const ACTIONS_HINT_ID = 'roles-actions-hint'

/**
 * System Config and Roles can only ever be ticked for the (locked) SuperAdmin role, and Users only for PM as well: for any
 * other role the box is off and cannot be changed.
 */
export const isReserved = (role: RoleAccess, permission: PermissionInfo) =>
  !role.locked && (permission.superAdminOnly || (permission.pmOrAbove && role.name !== 'PM'))

/** The pill and tooltip on a reserved row. */
export const reservedLabel = (permission: PermissionInfo) => (permission.superAdminOnly ? 'SuperAdmin only' : 'PM and SuperAdmin only')

/** Whether a module shows as ticked for a role, given the permissions it currently holds (a draft, if it has one). */
export const isTicked = (role: RoleAccess, permission: PermissionInfo, granted: PermissionKey[]) =>
  role.locked || (!isReserved(role, permission) && granted.includes(permission.key))
