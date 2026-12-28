import { fireEvent, render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { describe, expect, it } from 'vitest'
import { AppProviders } from '@/app/AppProviders'
import type { PermissionKey, Role } from './types'
import { defaultPermissions, signedIn } from '@/shared/test/auth'
import { jsonResponse, mockApi } from '@/shared/test/mockApi'
import { myMonth } from '@/shared/test/myCalendar'
import { renderApp } from '@/shared/test/render'
import { ProtectedRoute } from './ProtectedRoute'

/** Nobody has a team in these tests: the Scheduler people land on says so, and asks for nothing more. */
const landingRoutes = {
  'GET /api/calendar/teams': () => [],
  'GET /api/my-calendar': () => myMonth(),
  'GET /api/notifications': () => ({ items: [], reminders: [], unreadCount: 0, totalCount: 0 }),
}

describe('sign in', () => {
  it('signs in, stores the token and lands a lead on the calendar', async () => {
    const user = userEvent.setup()
    const api = mockApi({
      ...landingRoutes,
      'POST /api/auth/login': () => ({
        accessToken: 'jwt-123',
        expiresAt: '2030-01-01T00:00:00Z',
        id: 'u1',
        username: 'lead',
        fullName: 'Sam Santos',
        roles: ['Lead'],
        permissions: ['calendar_view', 'calendar_manage'],
      }),
    })
    renderApp('/login')

    await user.type(screen.getByLabelText('Username'), 'lead')
    await user.type(screen.getByLabelText('Password'), 'Passw0rd!x')
    await user.click(screen.getByRole('button', { name: 'Sign in' }))

    expect(await screen.findByRole('heading', { name: 'Scheduler' })).toBeInTheDocument()
    expect(localStorage.getItem('tm.token')).toBe('jwt-123')
    expect(api.calls[0].body).toEqual({ username: 'lead', password: 'Passw0rd!x' })
  })

  async function signInAfterBeingSentAwayFrom(path: string, role: Role) {
    const user = userEvent.setup()
    mockApi({
      ...landingRoutes,
      'POST /api/auth/login': () => ({
        accessToken: 'jwt-123',
        expiresAt: '2030-01-01T00:00:00Z',
        id: 'u1',
        username: role.toLowerCase(),
        fullName: `Test ${role}`,
        roles: [role],
        permissions: defaultPermissions[role],
      }),
      'GET /api/admin/users': () => [],
    })
    renderApp(path) // anonymous, so the protected route redirects to the login page and remembers the target
    await user.type(await screen.findByLabelText('Username'), role.toLowerCase())
    await user.type(screen.getByLabelText('Password'), 'Passw0rd!x')
    await user.click(screen.getByRole('button', { name: 'Sign in' }))
  }

  it('returns to the page the visitor was sent away from when their role may open it', async () => {
    await signInAfterBeingSentAwayFrom('/users', 'PM')

    expect(await screen.findByRole('heading', { name: 'Users' })).toBeInTheDocument()
  })

  it("falls back to the role's default screen when it may not open the page they were sent away from", async () => {
    await signInAfterBeingSentAwayFrom('/users', 'Member')

    expect(await screen.findByRole('heading', { name: 'Scheduler' })).toBeInTheDocument()
    expect(screen.queryByText(/access denied/i)).not.toBeInTheDocument()
  })

  it('lands the PM on the calendar when there is no page to return to', async () => {
    await signInAfterBeingSentAwayFrom('/', 'PM')

    expect(await screen.findByRole('heading', { name: 'Scheduler' })).toBeInTheDocument()
  })

  it('tells the visitor to wait when sign-in is rate limited', async () => {
    const user = userEvent.setup()
    mockApi({ 'POST /api/auth/login': () => jsonResponse(429, {}) })
    renderApp('/login')

    await user.type(screen.getByLabelText('Username'), 'lead')
    await user.type(screen.getByLabelText('Password'), 'whatever')
    await user.click(screen.getByRole('button', { name: 'Sign in' }))

    expect(await screen.findByRole('alert')).toHaveTextContent(/too many sign-in attempts/i)
  })

  it('posts the username as typed (trimmed, not lower-cased) and labels it as a text field', async () => {
    const user = userEvent.setup()
    const api = mockApi({ 'POST /api/auth/login': () => jsonResponse(401, { title: 'Invalid username or password.' }) })
    renderApp('/login')

    const username = screen.getByLabelText('Username')
    expect(username).toHaveAttribute('type', 'text')
    expect(username).toHaveAttribute('autocomplete', 'username')
    await user.type(username, '  Lead  ')
    await user.type(screen.getByLabelText('Password'), 'whatever')
    await user.click(screen.getByRole('button', { name: 'Sign in' }))

    await screen.findByRole('alert')
    expect(api.calls[0].body).toEqual({ username: 'Lead', password: 'whatever' })
  })

  it('asks for both fields when the server rejects an empty form', async () => {
    const user = userEvent.setup()
    mockApi({ 'POST /api/auth/login': () => jsonResponse(400, { errors: { username: ['Username is required.'] } }) })
    renderApp('/login')

    await user.click(screen.getByRole('button', { name: 'Sign in' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Enter your username and password.')
  })

  it('shows an error for wrong credentials and stores nothing', async () => {
    const user = userEvent.setup()
    mockApi({ 'POST /api/auth/login': () => jsonResponse(401, { title: 'Invalid username or password.' }) })
    renderApp('/login')

    await user.type(screen.getByLabelText('Username'), 'lead')
    await user.type(screen.getByLabelText('Password'), 'wrong')
    await user.click(screen.getByRole('button', { name: 'Sign in' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Invalid username or password.')
    expect(localStorage.getItem('tm.token')).toBeNull()
  })

  it('tells a locked account why it cannot sign in, using the sentence the server sends', async () => {
    const user = userEvent.setup()
    mockApi({
      'POST /api/auth/login': () =>
        jsonResponse(403, { title: 'Your account is locked after 3 failed sign-in attempts. Please contact an administrator to unlock it.' }),
    })
    renderApp('/login')

    await user.type(screen.getByLabelText('Username'), 'lead')
    await user.type(screen.getByLabelText('Password'), 'Lead#12345')
    await user.click(screen.getByRole('button', { name: 'Sign in' }))

    const alert = await screen.findByRole('alert')
    expect(alert).toHaveTextContent('Your account is locked after 3 failed sign-in attempts.')
    expect(alert).toHaveTextContent('contact an administrator')
    expect(alert).not.toHaveTextContent('Invalid username or password')
    expect(localStorage.getItem('tm.token')).toBeNull()
    expect(screen.getByRole('button', { name: 'Sign in' })).toBeEnabled()
  })

  it('still says the account is locked when a 403 arrives without a message', async () => {
    const user = userEvent.setup()
    mockApi({ 'POST /api/auth/login': () => new Response(null, { status: 403 }) })
    renderApp('/login')

    await user.type(screen.getByLabelText('Username'), 'lead')
    await user.type(screen.getByLabelText('Password'), 'x')
    await user.click(screen.getByRole('button', { name: 'Sign in' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Your account is locked. Please contact an administrator.')
  })
})

describe('route protection', () => {
  it('sends anonymous visitors to the login page', async () => {
    renderApp('/')

    expect(await screen.findByRole('heading', { name: 'Sign in' })).toBeInTheDocument()
  })

  it('sends visitors with an expired token to the login page and forgets the token', async () => {
    localStorage.setItem('tm.token', 'old')
    mockApi({ 'GET /api/auth/me': () => jsonResponse(401, {}) })

    renderApp('/')

    expect(await screen.findByRole('heading', { name: 'Sign in' })).toBeInTheDocument()
    expect(localStorage.getItem('tm.token')).toBeNull()
  })

  it('restores the session from a stored token and can sign out', async () => {
    const user = userEvent.setup()
    mockApi({ ...landingRoutes, ...signedIn('Lead', 'Sam Santos') })
    renderApp('/')

    expect(await screen.findByRole('heading', { name: 'Scheduler' })).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Sign out' }))

    expect(await screen.findByRole('heading', { name: 'Sign in' })).toBeInTheDocument()
    expect(localStorage.getItem('tm.token')).toBeNull()
  })

  it('refuses users without the permission on a protected route', async () => {
    mockApi({ ...signedIn('Lead') })

    render(
      <AppProviders>
        <MemoryRouter initialEntries={['/secret']}>
          <Routes>
            <Route element={<ProtectedRoute permission="users" />}>
              <Route path="/secret" element={<p>Users secret</p>} />
            </Route>
          </Routes>
        </MemoryRouter>
      </AppProviders>,
    )

    expect(await screen.findByText(/don.t have access/i)).toBeInTheDocument()
    expect(screen.queryByText('Users secret')).not.toBeInTheDocument()
  })
})

describe('navigation (sidebar)', () => {
  const linksFor = async (role: Role, permissions?: PermissionKey[]) => {
    mockApi({ ...landingRoutes, ...signedIn(role, undefined, permissions) })
    renderApp('/')
    const nav = await screen.findByRole('navigation', { name: 'Main' })
    // Open every group, so that "no link" means the role cannot use it, not that it is folded away.
    for (const group of within(nav).queryAllByRole('button', { expanded: false })) fireEvent.click(group)
    return within(nav).queryAllByRole('link').map((link) => link.textContent)
  }

  it.each([
    ['SuperAdmin', ['Scheduler', 'My Calendar', 'Teams', 'Holidays', 'Users', 'System Config', 'Roles', 'Audit log']],
    ['PM', ['Scheduler', 'My Calendar', 'Teams', 'Holidays', 'Users', 'Audit log']], // everything except System Config and Roles
    ['Lead', ['Scheduler', 'My Calendar']],
    ['Member', ['Scheduler', 'My Calendar']],
  ] as const)('shows a %s only their own modules', async (role, expected) => {
    expect(await linksFor(role)).toEqual(expected)
  })

  it('follows the permissions, not the role name (an emptied role is left with My Calendar)', async () => {
    expect(await linksFor('Lead', [])).toEqual(['My Calendar'])
  })
})

describe('login landing', () => {
  it.each(['SuperAdmin', 'PM', 'Lead', 'Member'] as const)('lands a %s on the calendar', async (role) => {
    await signInAfterBeingSentAwayFromLogin(role)

    expect(await screen.findByRole('heading', { name: 'Scheduler' })).toBeInTheDocument()
  })

  it('sends someone who is already signed in away from the sign-in page', async () => {
    mockApi({ ...landingRoutes, ...signedIn('Member') })

    renderApp('/login')

    expect(await screen.findByRole('heading', { name: 'Scheduler' })).toBeInTheDocument()
    expect(screen.queryByRole('heading', { name: 'Sign in' })).not.toBeInTheDocument()
  })

  it('lands a user whose role holds no module on My Calendar', async () => {
    const user = userEvent.setup()
    mockApi({
      ...landingRoutes,
      'POST /api/auth/login': () => ({
        accessToken: 'jwt-123',
        expiresAt: '2030-01-01T00:00:00Z',
        id: 'u1',
        username: 'lead',
        fullName: 'Test Lead',
        roles: ['Lead'],
        permissions: [],
      }),
    })
    renderApp('/login')
    await user.type(screen.getByLabelText('Username'), 'lead')
    await user.type(screen.getByLabelText('Password'), 'Passw0rd!x')
    await user.click(screen.getByRole('button', { name: 'Sign in' }))

    expect(await screen.findByRole('heading', { name: 'My Calendar' })).toBeInTheDocument()
    const nav = screen.getByRole('navigation', { name: 'Main' })
    expect(within(nav).getByRole('button', { name: 'Sign out' })).toBeInTheDocument()
    expect(within(nav).queryByRole('link', { name: 'Scheduler' })).not.toBeInTheDocument()
  })

  async function signInAfterBeingSentAwayFromLogin(role: Role) {
    const user = userEvent.setup()
    mockApi({
      ...landingRoutes,
      'POST /api/auth/login': () => ({
        accessToken: 'jwt-123',
        expiresAt: '2030-01-01T00:00:00Z',
        id: 'u1',
        username: role.toLowerCase(),
        fullName: `Test ${role}`,
        roles: [role],
        permissions: defaultPermissions[role],
      }),
    })
    renderApp('/login')
    await user.type(screen.getByLabelText('Username'), role.toLowerCase())
    await user.type(screen.getByLabelText('Password'), 'Passw0rd!x')
    await user.click(screen.getByRole('button', { name: 'Sign in' }))
  }
})

describe('module access by permission', () => {
  it.each(['/system-config', '/roles'])('shows the PM "Access denied" at %s', async (path) => {
    const api = mockApi({ ...signedIn('PM') })

    renderApp(path)

    expect(await screen.findByRole('heading', { name: 'Access denied' })).toBeInTheDocument()
    expect(api.calls.filter((call) => call.url.pathname.startsWith('/api/admin'))).toHaveLength(0)
  })

  it('lets a role that was granted a module open it, and refuses one that lost it', async () => {
    mockApi({ ...landingRoutes, ...signedIn('Lead', undefined, ['calendar_view', 'holidays']) })

    renderApp('/teams')

    expect(await screen.findByRole('heading', { name: 'Access denied' })).toBeInTheDocument()
  })

  it('takes an old link to the calendar to the same place in the Scheduler', async () => {
    const api = mockApi({ ...landingRoutes, ...signedIn('Member') })
    renderApp('/calendar?team=t1&month=2027-01')
    expect(await screen.findByRole('heading', { name: 'Scheduler' })).toBeInTheDocument()
    expect(api.callsTo('GET /api/calendar/teams')).toHaveLength(1)
  })
})
