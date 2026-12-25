import type { Role } from '@/features/auth'

export interface User {
  id: string
  username: string
  fullName: string
  roles: Role[]
  isActive: boolean
  /** Computed by the server for the signed-in caller; the only thing the UI uses to decide whether to offer Edit. */
  canManage: boolean
  /** Locked after repeated wrong passwords: cannot sign in until a SuperAdmin unlocks the account. */
  isLocked: boolean
  /** The signed-in caller may unlock this (locked) account: a SuperAdmin only. */
  canUnlock: boolean
}
export interface CreateUserInput {
  username: string
  fullName: string
  password: string
  role: string
}
export interface UpdateUserInput {
  fullName: string
  role: string
  isActive: boolean
  /** Go ahead although later assignments are removed. */
  confirm?: boolean
}
