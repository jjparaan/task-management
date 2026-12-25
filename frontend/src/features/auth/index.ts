// Public API of the auth slice: everything other slices and the app shell may use.
export { AuthProvider, useAuth } from './AuthContext'
export { ProtectedRoute } from './ProtectedRoute'
export { LOGIN_PATH, NO_ACCESS_PATH, canOpenPath, homePath, modulePaths, moduleOf } from './access'
export type { ModuleGroup, ModuleLink } from './access'
export { LoginPage } from './LoginPage'
export { NoAccessPage } from './NoAccessPage'
export type { LoginResponse, Me, PermissionKey, Role } from './types'
