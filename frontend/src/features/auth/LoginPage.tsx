import { useState } from 'react'
import type { FormEvent } from 'react'
import { Navigate, useLocation, useNavigate } from 'react-router-dom'
import { ApiError } from '@/shared/api/client'
import { canOpenPath, homePath } from './access'
import { useAuth } from './AuthContext'
import { Field } from '@/shared/components/Field'

export function LoginPage() {
  const { login, user } = useAuth()
  const navigate = useNavigate()
  const location = useLocation()
  const [username, setUsername] = useState('')
  const [password, setPassword] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)
  const from = (location.state as { from?: string } | null)?.from

  async function onSubmit(event: FormEvent) {
    event.preventDefault()
    setError(null)
    setBusy(true)
    try {
      const me = await login(username.trim(), password)
      // Return to the page they were sent away from only if this account may open it; otherwise the first module they hold.
      navigate(from && canOpenPath(from, me.permissions) ? from : homePath(me.permissions), { replace: true })
    } catch (caught) {
      if (caught instanceof ApiError && caught.status === 401) setError('Invalid username or password.')
      // A locked account is told so (the server's message says why and who can fix it).
      else if (caught instanceof ApiError && caught.status === 403)
        setError(caught.message.startsWith('Request failed') ? 'Your account is locked. Please contact an administrator.' : caught.message)
      else if (caught instanceof ApiError && caught.status === 400) setError('Enter your username and password.')
      else if (caught instanceof ApiError && caught.status === 429) setError('Too many sign-in attempts. Please wait a minute and try again.')
      else setError('Could not sign in. Please try again.')
      setBusy(false)
    }
  }

  // Already signed in (a bookmark of this page): nothing to do here.
  if (user && !busy) return <Navigate to={homePath(user.permissions)} replace />

  return (
    <main className="container login">
      <form className="stack card" onSubmit={onSubmit} noValidate>
        <p className="login__brand">Task Management</p>
        <h1>Sign in</h1>
        {error && (
          <div role="alert" className="alert alert--error">
            {error}
          </div>
        )}
        <Field id="username" label="Username">
          <input
            id="username"
            type="text"
            autoComplete="username"
            value={username}
            onChange={(e) => setUsername(e.target.value)}
          />
        </Field>
        <Field id="password" label="Password">
          <input
            id="password"
            type="password"
            autoComplete="current-password"
            value={password}
            onChange={(e) => setPassword(e.target.value)}
          />
        </Field>
        <button type="submit" className="btn btn-primary btn-block" disabled={busy}>
          Sign in
        </button>
      </form>
    </main>
  )
}
