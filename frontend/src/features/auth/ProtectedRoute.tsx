import { Navigate, Outlet, useLocation } from 'react-router-dom'
import type { PermissionKey } from './types'
import { ForbiddenPage } from './ForbiddenPage'
import { LOGIN_PATH } from './access'
import { useAuth } from './AuthContext'
import { FirstLoad } from '@/shared/components/FirstLoad'

/** Layout route: lets signed-in users (optionally those holding a permission) through to its child routes. */
export function ProtectedRoute({ permission }: { permission?: PermissionKey }) {
  const { user, loading, can } = useAuth()
  const location = useLocation()

  if (loading) return <FirstLoad pending label="Loading…" shapes={<div className="admin-topbar admin-topbar--shape" />} />
  if (!user) return <Navigate to={LOGIN_PATH} replace state={{ from: location.pathname + location.search }} />
  if (permission && !can(permission)) return <ForbiddenPage />
  return <Outlet />
}
