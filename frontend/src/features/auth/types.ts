/** A role name. The four built-in roles are SuperAdmin, PM, Lead and Member; a SuperAdmin can add others. */
export type Role = string
/** A permission opens a module's screens and its API; `calendar_manage` and `all_teams` widen the Calendar instead. */
export type PermissionKey =
  | 'calendar_view'
  | 'calendar_manage'
  | 'all_teams'
  | 'teams'
  | 'holidays'
  | 'users'
  | 'system_config'
  | 'roles'
  | 'audit'

export interface Me {
  id: string
  username: string
  fullName: string
  roles: Role[]
  /** Computed live by the server for this user's roles, in menu order. */
  permissions: PermissionKey[]
}
export interface LoginResponse extends Me {
  accessToken: string
  expiresAt: string
}
