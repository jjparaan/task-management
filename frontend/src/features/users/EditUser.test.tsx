import { render, screen, waitFor, within } from '@testing-library/react'
import { useQueryClient } from '@tanstack/react-query'
import type { QueryClient } from '@tanstack/react-query'
import { useEffect } from 'react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import type { UpdateUserInput, User } from './types'
import { signedIn } from '@/shared/test/auth'
import { jsonResponse, mockApi } from '@/shared/test/mockApi'
import type { MockRequest } from '@/shared/test/mockApi'
import { AppProviders } from '@/app/AppProviders'
import { renderApp } from '@/shared/test/render'
import { UsersPage } from './UsersPage'

const USERS = 'GET /api/admin/users'
const ROLES = 'GET /api/admin/users/roles'
const UPDATE = 'PUT /api/admin/users/u2'
const RESET = 'POST /api/admin/users/u2/password'

const person = (overrides: Partial<User>): User => ({
  id: 'u2',
  username: 'sam',
  fullName: 'Sam Santos',
  roles: ['Lead'],
  isActive: true,
  canManage: true,
  isLocked: false,
  canUnlock: false,
  ...overrides,
})

const superAdmin = person({ id: 'u0', username: 'root', fullName: 'Root Admin', roles: ['SuperAdmin'], canManage: false })

async function openEditor(user: ReturnType<typeof userEvent.setup>, name = 'Sam Santos') {
  await user.click(await screen.findByRole('button', { name: `Edit ${name}` }))
  return screen.findByRole('dialog')
}

function CaptureClient({ onClient }: { onClient: (client: QueryClient) => void }) {
  const client = useQueryClient()
  useEffect(() => {
    onClient(client)
  }, [client, onClient])
  return null
}

describe('UsersPage: status and Edit', () => {
  it('shows an Active or Inactive badge on every row and mutes inactive rows', async () => {
    mockApi({
      ...signedIn('PM'),
      [USERS]: () => [person({}), person({ id: 'u3', username: 'ivy', fullName: 'Ivy Reyes', roles: ['Member'], isActive: false })],
    })
    renderApp('/users')

    const table = await screen.findByRole('table', { name: 'Users' })
    const [, active, inactive] = within(table).getAllByRole('row')
    expect(within(active).getByText('Active')).toBeInTheDocument()
    expect(active).not.toHaveClass('data-row--inactive')
    expect(within(inactive).getByText('Inactive')).toBeInTheDocument()
    expect(inactive).toHaveClass('data-row--inactive')
  })

  it('marks a locked account with a Locked badge next to its status', async () => {
    mockApi({ ...signedIn('PM'), [USERS]: () => [person({}), person({ id: 'u3', username: 'lee', fullName: 'Lee Locked', isLocked: true })] })
    renderApp('/users')

    const table = await screen.findByRole('table', { name: 'Users' })
    const [, normal, locked] = within(table).getAllByRole('row')
    expect(within(normal).queryByText('Locked')).not.toBeInTheDocument()
    expect(within(locked).getByText('Locked')).toBeInTheDocument()
    expect(within(locked).getByText('Active')).toBeInTheDocument()
  })

  it('offers Edit only on rows the server says can be managed', async () => {
    mockApi({ ...signedIn('PM'), [USERS]: () => [superAdmin, person({})] })
    renderApp('/users')

    expect(await screen.findByRole('button', { name: 'Edit Sam Santos' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Edit Root Admin' })).not.toBeInTheDocument()
    expect(screen.getAllByRole('button', { name: /^Edit / })).toHaveLength(1)
  })
})

describe('Edit user dialog', () => {
  it('starts from the current values, moves focus in and returns it to Edit on Cancel', async () => {
    const user = userEvent.setup()
    mockApi({ ...signedIn('PM'), [ROLES]: () => ['Lead', 'Member'], [USERS]: () => [person({ roles: ['Member'] })] })
    renderApp('/users')

    const edit = await screen.findByRole('button', { name: 'Edit Sam Santos' })
    await user.click(edit)
    const dialog = await screen.findByRole('dialog', { name: 'Edit Sam Santos' })

    expect(within(dialog).getByLabelText('Full name')).toHaveValue('Sam Santos')
    expect(within(dialog).getByLabelText('Role')).toHaveValue('Member')
    expect(within(dialog).getByLabelText('Active')).toBeChecked()
    expect(dialog).toContainElement(document.activeElement as HTMLElement)

    await user.click(within(dialog).getByRole('button', { name: 'Cancel' }))
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    expect(edit).toHaveFocus()
  })

  it('offers only Lead and Member for a role', async () => {
    const user = userEvent.setup()
    mockApi({ ...signedIn('PM'), [ROLES]: () => ['Lead', 'Member'], [USERS]: () => [person({})] })
    renderApp('/users')

    const dialog = await openEditor(user)

    await waitFor(() =>
      expect(within(within(dialog).getByLabelText('Role')).getAllByRole('option').map((o) => o.textContent)).toEqual(['Lead', 'Member']),
    )
  })

  it('lists the assignable roles, shows a custom role as the current one, and saves a change to another', async () => {
    const user = userEvent.setup()
    const calls = mockApi({
      ...signedIn('PM'),
      [USERS]: () => [person({ roles: ['Cashier'] })],
      [ROLES]: () => ['Lead', 'Member', 'Cashier'],
      [UPDATE]: () => person({ roles: ['Member'] }),
    })
    renderApp('/users')

    const dialog = await openEditor(user)
    const select = within(dialog).getByLabelText('Role')
    await waitFor(() => expect(within(select).getAllByRole('option').map((o) => o.textContent)).toEqual(['Lead', 'Member', 'Cashier']))
    expect(select).toHaveValue('Cashier')
    await user.selectOptions(select, 'Member')
    await user.click(within(dialog).getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(calls.callsTo(UPDATE)).toHaveLength(1))
    expect(calls.callsTo(UPDATE)[0].body).toMatchObject({ role: 'Member' })
  })

  it('sends the edited values, then closes and refreshes the list', async () => {
    const user = userEvent.setup()
    const users = [person({})]
    const api = mockApi({
      ...signedIn('PM'),
      [ROLES]: () => ['Lead', 'Member'],
      [USERS]: () => users,
      [UPDATE]: (request: MockRequest) => {
        const input = request.body as UpdateUserInput
        users[0] = person({ fullName: input.fullName, roles: [input.role as 'Member'], isActive: input.isActive })
        return users[0]
      },
    })
    renderApp('/users')

    const dialog = await openEditor(user)
    const name = within(dialog).getByLabelText('Full name')
    await user.clear(name)
    await user.type(name, '  Samantha Santos ')
    await user.selectOptions(within(dialog).getByLabelText('Role'), 'Member')
    await user.click(within(dialog).getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    expect(api.callsTo(UPDATE)).toHaveLength(1)
    expect(api.callsTo(UPDATE)[0].body).toEqual({ fullName: 'Samantha Santos', role: 'Member', isActive: true, confirm: false })
    expect(await screen.findByText('Samantha Santos')).toBeInTheDocument()
    expect(screen.queryByText('Sam Santos')).not.toBeInTheDocument()
  })

  it('deactivates through the Active switch, which explains the sign-out', async () => {
    const user = userEvent.setup()
    const api = mockApi({ ...signedIn('PM'), [ROLES]: () => ['Lead', 'Member'], [USERS]: () => [person({})], [UPDATE]: () => person({ isActive: false }) })
    renderApp('/users')

    const dialog = await openEditor(user)
    const active = within(dialog).getByRole('switch', { name: 'Active' })
    expect(active).toHaveAccessibleDescription(/signs the person out.*cannot sign in.*switched back on/i)
    await user.click(active)
    await user.click(within(dialog).getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(api.callsTo(UPDATE)).toHaveLength(1))
    expect(api.callsTo(UPDATE)[0].body).toEqual({ fullName: 'Sam Santos', role: 'Lead', isActive: false, confirm: false })
  })

  it('reactivates an inactive account', async () => {
    const user = userEvent.setup()
    const api = mockApi({ ...signedIn('PM'), [ROLES]: () => ['Lead', 'Member'], [USERS]: () => [person({ isActive: false })], [UPDATE]: () => person({}) })
    renderApp('/users')

    const dialog = await openEditor(user)
    expect(within(dialog).getByLabelText('Active')).not.toBeChecked()
    await user.click(within(dialog).getByLabelText('Active'))
    await user.click(within(dialog).getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(api.callsTo(UPDATE)).toHaveLength(1))
    expect(api.callsTo(UPDATE)[0].body).toMatchObject({ isActive: true })
  })

  it('lets a SuperAdmin change the role of a PM account', async () => {
    const user = userEvent.setup()
    const api = mockApi({
      ...signedIn('SuperAdmin'),
      [ROLES]: () => ['PM', 'Lead', 'Member'],
      [USERS]: () => [person({ roles: ['PM'], fullName: 'Olivia Manager' })],
      [UPDATE]: () => person({ roles: ['Lead'], fullName: 'Olivia Manager' }),
    })
    renderApp('/users')

    const dialog = await openEditor(user, 'Olivia Manager')
    const role = within(dialog).getByLabelText('Role')
    expect(role).toHaveValue('PM')
    await waitFor(() => expect(within(role).getAllByRole('option')).toHaveLength(3))
    await user.selectOptions(role, 'Lead')
    await user.click(within(dialog).getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(api.callsTo(UPDATE)).toHaveLength(1))
    expect(api.callsTo(UPDATE)[0].body).toEqual({ fullName: 'Olivia Manager', role: 'Lead', isActive: true, confirm: false })
  })

  it('asks before switching off someone with later assignments, lists the days, and Cancel keeps the form as it was', async () => {
    const user = userEvent.setup()
    const api = mockApi({
      ...signedIn('PM'),
      [ROLES]: () => ['Lead', 'Member'],
      [USERS]: () => [person({})],
      [UPDATE]: (request: MockRequest) =>
        (request.body as { confirm: boolean }).confirm
          ? person({ isActive: false })
          : jsonResponse(409, { title: 'This removes 2 later assignments.', needsConfirmation: true, dates: ['2027-01-04', '2027-01-08'] }),
    })
    renderApp('/users')
    await user.click(within(await openEditor(user)).getByLabelText('Active'))
    await user.click(screen.getByRole('button', { name: 'Save' }))

    let question = await screen.findByRole('dialog', { name: 'Deactivate Sam Santos?' })
    expect(screen.getAllByRole('dialog')).toHaveLength(1)
    expect(question).toHaveTextContent('This removes 2 later assignments.')
    expect(within(question).getAllByRole('listitem').map((d) => d.textContent)).toEqual(['Mon, Jan 4, 2027', 'Fri, Jan 8, 2027'])
    await user.click(within(question).getByRole('button', { name: 'Cancel' }))

    const form = await screen.findByRole('dialog', { name: 'Edit Sam Santos' })
    expect(within(form).getByLabelText('Active')).not.toBeChecked()
    await user.click(within(form).getByRole('button', { name: 'Save' }))
    question = await screen.findByRole('dialog', { name: 'Deactivate Sam Santos?' })
    await user.click(within(question).getByRole('button', { name: 'Deactivate Sam Santos' }))

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    expect(api.callsTo(UPDATE).map((call) => (call.body as { confirm: boolean }).confirm)).toEqual([false, false, true])
  })

  it('shows server validation errors on their fields and keeps the dialog open', async () => {
    const user = userEvent.setup()
    mockApi({
      ...signedIn('PM'),
      [ROLES]: () => ['Lead', 'Member'],
      [USERS]: () => [person({})],
      [UPDATE]: () =>
        jsonResponse(400, {
          title: 'Invalid',
          errors: { fullName: ['Full name is required.'], role: ['Role is not allowed.'], isActive: ['Cannot change this.'] },
        }),
    })
    renderApp('/users')

    const dialog = await openEditor(user)
    await user.clear(within(dialog).getByLabelText('Full name'))
    await user.click(within(dialog).getByRole('button', { name: 'Save' }))

    const name = within(dialog).getByLabelText('Full name')
    await waitFor(() => expect(name).toBeInvalid())
    expect(name).toHaveAccessibleDescription('Full name is required.')
    expect(within(dialog).getByLabelText('Role')).toHaveAccessibleDescription('Role is not allowed.')
    expect(within(dialog).getByLabelText('Active')).toHaveAccessibleDescription(/Cannot change this\./)
    expect(within(dialog).queryByRole('alert')).not.toBeInTheDocument()
    expect(screen.getByRole('dialog')).toBeInTheDocument()
  })

  it.each([
    [403, 'You cannot change your own account here.'],
    [404, 'This user no longer exists.'],
    [409, 'That change is not allowed here.'],
  ])('shows an alert for a %i refusal and keeps the dialog open', async (status, message) => {
    const user = userEvent.setup()
    mockApi({ ...signedIn('PM'), [ROLES]: () => ['Lead', 'Member'], [USERS]: () => [person({})], [UPDATE]: () => jsonResponse(status, { title: status === 404 ? 'Not Found' : message }) })
    renderApp('/users')

    const dialog = await openEditor(user)
    await user.click(within(dialog).getByRole('button', { name: 'Save' }))

    expect(await within(dialog).findByRole('alert')).toHaveTextContent(message)
    expect(screen.getByRole('dialog')).toBeInTheDocument()
  })

  it('shows a generic alert when the network fails', async () => {
    const user = userEvent.setup()
    mockApi({
      ...signedIn('PM'),
      [ROLES]: () => ['Lead', 'Member'],
      [USERS]: () => [person({})],
      [UPDATE]: () => {
        throw new TypeError('Failed to fetch')
      },
    })
    renderApp('/users')

    const dialog = await openEditor(user)
    await user.click(within(dialog).getByRole('button', { name: 'Save' }))

    expect(await within(dialog).findByRole('alert')).toHaveTextContent('Could not save the changes.')
  })
})

describe('Locked accounts', () => {
  const UNLOCK = 'POST /api/admin/users/u2/unlock'

  it('shows nothing about locking for an account that is not locked', async () => {
    const user = userEvent.setup()
    mockApi({ ...signedIn('SuperAdmin'), [ROLES]: () => ['Lead', 'Member'], [USERS]: () => [person({ canUnlock: true })] })
    renderApp('/users')

    const dialog = await openEditor(user)

    expect(within(dialog).queryByText('Account locked')).not.toBeInTheDocument()
    expect(within(dialog).queryByRole('button', { name: 'Unlock account' })).not.toBeInTheDocument()
  })

  it('lets a SuperAdmin unlock a locked account, then confirms and moves focus to the dialog heading', async () => {
    const user = userEvent.setup()
    let locked = true
    const api = mockApi({
      ...signedIn('SuperAdmin'),
      [ROLES]: () => ['Lead', 'Member'],
      [USERS]: () => [person({ isLocked: locked, canUnlock: locked })],
      [UNLOCK]: () => {
        locked = false
        return person({})
      },
    })
    renderApp('/users')

    const dialog = await openEditor(user)
    expect(within(dialog).getByRole('heading', { name: 'Account locked' })).toBeInTheDocument()
    expect(dialog).toHaveTextContent('3 failed sign-in attempts')
    await user.click(within(dialog).getByRole('button', { name: 'Unlock account' }))

    expect(await screen.findByText('Account unlocked. They can sign in again.')).toBeInTheDocument()
    expect(within(dialog).getByRole('heading', { name: /^Edit / })).toHaveFocus()
    expect(api.callsTo(UNLOCK)).toHaveLength(1)
    expect(within(dialog).queryByText('Account locked')).not.toBeInTheDocument()
    // The list behind the dialog is refetched, so its Locked badge goes too.
    await waitFor(() => expect(within(screen.getByRole('table', { name: 'Users' })).queryByText('Locked')).not.toBeInTheDocument())
    expect(screen.getByRole('dialog')).toBeInTheDocument()
  })

  it('tells someone who cannot unlock that only a SuperAdmin can, with no Unlock button', async () => {
    const user = userEvent.setup()
    mockApi({ ...signedIn('PM'), [ROLES]: () => ['Lead', 'Member'], [USERS]: () => [person({ isLocked: true, canUnlock: false })] })
    renderApp('/users')

    const dialog = await openEditor(user)

    expect(within(dialog).getByRole('heading', { name: 'Account locked' })).toBeInTheDocument()
    expect(dialog).toHaveTextContent('Only a SuperAdmin can unlock it.')
    expect(within(dialog).queryByRole('button', { name: 'Unlock account' })).not.toBeInTheDocument()
  })

  it('shows an alert when the unlock is refused and keeps the account marked locked', async () => {
    const user = userEvent.setup()
    mockApi({
      ...signedIn('SuperAdmin'),
      [ROLES]: () => ['Lead', 'Member'],
      [USERS]: () => [person({ isLocked: true, canUnlock: true })],
      [UNLOCK]: () => jsonResponse(403, { title: 'Only a SuperAdmin can unlock accounts.' }),
    })
    renderApp('/users')

    const dialog = await openEditor(user)
    await user.click(within(dialog).getByRole('button', { name: 'Unlock account' }))

    expect(await within(dialog).findByRole('alert')).toHaveTextContent('Only a SuperAdmin can unlock accounts.')
    expect(within(dialog).getByRole('heading', { name: 'Account locked' })).toBeInTheDocument()
    expect(screen.queryByText(/^(Account unlocked|Password reset)\./)).not.toBeInTheDocument()
  })

  it('shows a generic alert when the network fails during unlock', async () => {
    const user = userEvent.setup()
    mockApi({
      ...signedIn('SuperAdmin'),
      [ROLES]: () => ['Lead', 'Member'],
      [USERS]: () => [person({ isLocked: true, canUnlock: true })],
      [UNLOCK]: () => {
        throw new TypeError('Failed to fetch')
      },
    })
    renderApp('/users')

    const dialog = await openEditor(user)
    await user.click(within(dialog).getByRole('button', { name: 'Unlock account' }))

    expect(await within(dialog).findByRole('alert')).toHaveTextContent('Could not unlock the account.')
  })
})

describe('Reset password', () => {
  it('uses a password field that is not autofilled, in a separate section', async () => {
    const user = userEvent.setup()
    mockApi({ ...signedIn('PM'), [ROLES]: () => ['Lead', 'Member'], [USERS]: () => [person({})] })
    renderApp('/users')

    const dialog = await openEditor(user)
    const field = within(dialog).getByLabelText('New password')
    expect(field).toHaveAttribute('type', 'password')
    expect(field).toHaveAttribute('autocomplete', 'new-password')
    expect(within(dialog).getByRole('form', { name: 'Reset password' })).toContainElement(field)
    expect(within(dialog).getByRole('button', { name: 'Reset password' })).toBeDisabled()
  })

  it('posts the new password, confirms, clears the field and leaves the account details alone', async () => {
    const user = userEvent.setup()
    const api = mockApi({
      ...signedIn('PM'),
      [ROLES]: () => ['Lead', 'Member'],
      [USERS]: () => [person({})],
      [RESET]: () => new Response(null, { status: 204 }),
    })
    renderApp('/users')

    const dialog = await openEditor(user)
    await user.type(within(dialog).getByLabelText('New password'), 'N3w!password')
    await user.click(within(dialog).getByRole('button', { name: 'Reset password' }))

    expect(await screen.findByText('Password reset. Share it with the user securely; their current sign-in has been ended.')).toBeInTheDocument()
    expect(api.callsTo(RESET)).toHaveLength(1)
    expect(api.callsTo(RESET)[0].body).toEqual({ newPassword: 'N3w!password' })
    expect(within(dialog).getByLabelText('New password')).toHaveValue('')
    expect(api.callsTo(UPDATE)).toHaveLength(0)
    expect(screen.getByRole('dialog')).toBeInTheDocument()
  })

  it('does not keep the new password in react-query state', async () => {
    const user = userEvent.setup()
    let client: QueryClient | undefined
    mockApi({ ...signedIn('PM'), [ROLES]: () => ['Lead', 'Member'], [USERS]: () => [person({})], [RESET]: () => new Response(null, { status: 204 }) })
    render(
      <AppProviders>
        <UsersPage />
        <CaptureClient onClient={(c) => (client = c)} />
      </AppProviders>,
    )

    const dialog = await openEditor(user)
    await user.type(within(dialog).getByLabelText('New password'), 'N3w!password')
    await user.click(within(dialog).getByRole('button', { name: 'Reset password' }))
    await screen.findByText(/^Password reset\./)

    await waitFor(() => {
      const remembered = client!.getMutationCache().getAll().map((m) => JSON.stringify(m.state.variables ?? null))
      expect(remembered.join('')).not.toContain('N3w!password')
    })
  })

  it('shows the server password errors on the field and keeps what was typed', async () => {
    const user = userEvent.setup()
    mockApi({
      ...signedIn('PM'),
      [ROLES]: () => ['Lead', 'Member'],
      [USERS]: () => [person({})],
      [RESET]: () => jsonResponse(400, { errors: { newPassword: ['Passwords must be at least 8 characters.'] } }),
    })
    renderApp('/users')

    const dialog = await openEditor(user)
    await user.type(within(dialog).getByLabelText('New password'), 'short')
    await user.click(within(dialog).getByRole('button', { name: 'Reset password' }))

    const field = within(dialog).getByLabelText('New password')
    await waitFor(() => expect(field).toBeInvalid())
    expect(field).toHaveAccessibleDescription('Passwords must be at least 8 characters.')
    expect(within(dialog).queryByRole('alert')).not.toBeInTheDocument()
    expect(screen.queryByText(/^(Account unlocked|Password reset)\./)).not.toBeInTheDocument()
  })

  it('shows an alert when the reset is refused', async () => {
    const user = userEvent.setup()
    mockApi({ ...signedIn('PM'), [ROLES]: () => ['Lead', 'Member'], [USERS]: () => [person({})], [RESET]: () => jsonResponse(403, { title: 'Only a SuperAdmin can manage PM accounts.' }) })
    renderApp('/users')

    const dialog = await openEditor(user)
    await user.type(within(dialog).getByLabelText('New password'), 'N3w!password')
    await user.click(within(dialog).getByRole('button', { name: 'Reset password' }))

    expect(await within(dialog).findByRole('alert')).toHaveTextContent('Only a SuperAdmin can manage PM accounts.')
    expect(screen.queryByText(/^(Account unlocked|Password reset)\./)).not.toBeInTheDocument()
  })
})
