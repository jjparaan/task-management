import { Navigate, Outlet, useLocation } from 'react-router-dom'
import type { PermissionKey } from './types'
import { ForbiddenPage } from './ForbiddenPage'
import { LOGIN_PATH } from './access'
import { useAuth } from './AuthContext'

/** Layout route: lets signed-in users (optionally those holding a permission) through to its child routes. */
export function ProtectedRoute({ permission }: { permission?: PermissionKey }) {
  const { user, loading, can } = useAuth()
  const location = useLocation()

  if (loading) return <p role="status" className="container page">Loading…</p>
  if (!user) return <Navigate to={LOGIN_PATH} replace state={{ from: location.pathname + location.search }} />
  if (permission && !can(permission)) return <ForbiddenPage />
  return <Outlet />
}
