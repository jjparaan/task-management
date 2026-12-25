import { Navigate } from 'react-router-dom'
import { NO_ACCESS_PATH, homePath } from './access'
import { useAuth } from './AuthContext'

/** Shown inside the app's layout to a signed-in user whose roles currently hold no module. */
export function NoAccessPage() {
  const { permissions } = useAuth()
  // Someone who does have a module has no business here (e.g. a bookmark from before their access was granted).
  const home = homePath(permissions)
  if (home !== NO_ACCESS_PATH) return <Navigate to={home} replace />

  return (
    <div className="stack">
      <h1>No access yet</h1>
      <p>Your role has no access to any module yet. Ask your administrator.</p>
    </div>
  )
}
