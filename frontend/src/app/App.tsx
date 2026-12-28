import { Navigate, Route, Routes, useLocation } from 'react-router-dom'
import { LoginPage, ProtectedRoute, homePath, useAuth } from '@/features/auth'
import { AdminLayout } from './layouts/AdminLayout'
import { NotFoundPage } from './pages/NotFoundPage'
import { AuditLogPage } from '@/features/audit'
import { CalendarPage } from '@/features/calendar'
import { HolidaysPage } from '@/features/holidays'
import { MyCalendarPage } from '@/features/my-calendar'
import { RolesPage } from '@/features/roles'
import { SystemConfigPage } from '@/features/settings'
import { TeamsPage } from '@/features/teams'
import { UsersPage } from '@/features/users'

/** `/` has no page of its own: send each user to the first module they may open. */
function Home() {
  const { permissions } = useAuth()
  return <Navigate to={homePath(permissions)} replace />
}

/** The Scheduler was once called Calendar: links from that time still work. */
function OldCalendarLink() {
  return <Navigate to={`/scheduler${useLocation().search}`} replace />
}

export function App() {
  return (
    <Routes>
      <Route path="login" element={<LoginPage />} />
      <Route path="calendar" element={<OldCalendarLink />} />

      <Route element={<ProtectedRoute />}>
        <Route element={<AdminLayout />}>
          <Route index element={<Home />} />
          <Route path="my-calendar" element={<MyCalendarPage />} />
          <Route element={<ProtectedRoute permission="calendar_view" />}>
            <Route path="scheduler" element={<CalendarPage />} />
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
