import { Navigate, Route, Routes } from 'react-router-dom'
import { LoginPage, NoAccessPage, ProtectedRoute, homePath, useAuth } from '@/features/auth'
import { AdminLayout } from './layouts/AdminLayout'
import { NotFoundPage } from './pages/NotFoundPage'
import { AuditLogPage } from '@/features/audit'
import { CalendarPage } from '@/features/calendar'
import { HolidaysPage } from '@/features/holidays'
import { RolesPage } from '@/features/roles'
import { SystemConfigPage } from '@/features/settings'
import { TeamsPage } from '@/features/teams'
import { UsersPage } from '@/features/users'

/** `/` has no page of its own: send each user to the first module they may open. */
function Home() {
  const { permissions } = useAuth()
  return <Navigate to={homePath(permissions)} replace />
}

export function App() {
  return (
    <Routes>
      <Route path="login" element={<LoginPage />} />

      <Route element={<ProtectedRoute />}>
        <Route element={<AdminLayout />}>
          <Route index element={<Home />} />
          <Route path="no-access" element={<NoAccessPage />} />
          <Route element={<ProtectedRoute permission="calendar_view" />}>
            <Route path="calendar" element={<CalendarPage />} />
          </Route>
          <Route element={<ProtectedRoute permission="teams" />}>
            <Route path="teams" element={<TeamsPage />} />
          </Route>
          <Route element={<ProtectedRoute permission="holidays" />}>
            <Route path="holidays" element={<HolidaysPage />} />
          </Route>
          <Route element={<ProtectedRoute permission="users" />}>
            <Route path="users" element={<UsersPage />} />
          </Route>
          <Route element={<ProtectedRoute permission="system_config" />}>
            <Route path="system-config" element={<SystemConfigPage />} />
          </Route>
          <Route element={<ProtectedRoute permission="roles" />}>
            <Route path="roles" element={<RolesPage />} />
          </Route>
          <Route element={<ProtectedRoute permission="audit" />}>
            <Route path="audit" element={<AuditLogPage />} />
          </Route>
          <Route path="*" element={<NotFoundPage />} />
        </Route>
      </Route>
    </Routes>
  )
}
