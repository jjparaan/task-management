import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import type { PermissionKey } from '@/features/auth'
import type { RoleUpdate, RolesMatrix } from './types'
import { signedIn } from '@/shared/test/auth'
import { customRole, rolesMatrix } from '@/shared/test/fixtures'
import { jsonResponse, mockApi } from '@/shared/test/mockApi'
import type { MockRequest } from '@/shared/test/mockApi'
import { renderApp } from '@/shared/test/render'

const ROLES = 'GET /api/admin/roles'
const SAVE = 'PUT /api/admin/roles'

/** An in-memory API: GET returns the matrix, PUT replaces the sent roles' grants and returns the matrix. */
function rolesServer(initial: RolesMatrix = rolesMatrix()) {
  const matrix: RolesMatrix = structuredClone(initial)
  return {
    matrix,
    routes: {
      ...signedIn('SuperAdmin'),
      [ROLES]: () => matrix,
      [SAVE]: (request: MockRequest) => {
        for (const item of (request.body as { roles: RoleUpdate[] }).roles)
          matrix.roles.find((r) => r.name === item.name)!.permissions = item.permissions
        return matrix
      },
    },
  }
}

/** The checkbox for a module of the SELECTED role: select the role first (see pick). */
const box = (role: string, module: string) => screen.getByRole('checkbox', { name: `${role} can access ${module}` })
const roleList = () => screen.getByRole('list', { name: 'Roles' })
/** A role's button in the left list (its name comes first, so a name prefix finds it). */
const roleItem = (role: string) => within(roleList()).getByRole('button', { name: new RegExp(`^${role}`) })
const modules = (role: string) => screen.getByRole('region', { name: `Modules for ${role}` })
type User = ReturnType<typeof userEvent.setup>
/** Selects a role in the list, which shows its checklist. */
const pick = (user: User, role: string) => user.click(roleItem(role))
const save = () => screen.getByRole('button', { name: 'Save' })
const discard = () => screen.getByRole('button', { name: 'Discard' })

async function openPage() {
  renderApp('/roles')
  await screen.findByRole('list', { name: 'Roles' })
}

describe('RolesPage', () => {
  it('shows the heading, the helper text and the role list with the first role selected', async () => {
    mockApi(rolesServer().routes)

    await openPage()

    expect(screen.getByRole('heading', { name: 'Roles' })).toBeInTheDocument()
    expect(
      screen.getByText(
        'Choose which modules each role can open. Changes apply immediately. SuperAdmin always has full access and cannot be changed.',
      ),
    ).toBeInTheDocument()
    const names = within(roleList()).getAllByRole('listitem').map((item) => item.querySelector('.roles-role-name')?.textContent)
    expect(names).toEqual(['SuperAdmin', 'PM', 'Lead', 'Member'])
    expect(roleItem('SuperAdmin')).toHaveAttribute('aria-current', 'true')
    expect(roleItem('PM')).not.toHaveAttribute('aria-current')
    expect(screen.getByRole('heading', { name: 'SuperAdmin', level: 2 })).toBeInTheDocument()
  })

  it('lists every role with its user count and how many modules it can open, with no status labels', async () => {
    mockApi(withCashier(2).routes)

    await openPage()

    const summaries = within(roleList())
      .getAllByRole('listitem')
      .map((item) => [item.querySelector('.roles-role-name')?.textContent, item.querySelector('.roles-item__summary')?.textContent])
    expect(summaries).toEqual([
      ['SuperAdmin', '1 user · 9 of 9 modules'],
      ['PM', '1 user · 7 of 9 modules'],
      ['Lead', '3 users · 2 of 9 modules'],
      ['Member', '1 user · 2 of 9 modules'],
      ['Cashier', '2 users · 1 of 9 modules'],
    ])
    expect(screen.queryByText('Locked')).not.toBeInTheDocument()
    expect(screen.queryByText('Built-in')).not.toBeInTheDocument()
  })

  it('shows the checklist of the role that is clicked, one row per module with its description', async () => {
    const user = userEvent.setup()
    mockApi(rolesServer().routes)
    await openPage()

    await pick(user, 'Lead')

    expect(roleItem('Lead')).toHaveAttribute('aria-current', 'true')
    expect(roleItem('SuperAdmin')).not.toHaveAttribute('aria-current')
    expect(screen.getByRole('heading', { name: 'Lead', level: 2 })).toBeInTheDocument()
    const rows = within(modules('Lead')).getAllByRole('listitem')
    expect(rows.map((row) => row.textContent)).toEqual([
      'SchedulerSee the schedule of your own team and of teams you lead.',
      'Manage SchedulerAssign people, auto-assign and record days off in teams you lead. Includes Scheduler.',
      'All teamsUse the two Scheduler permissions on every team, not only your own.',
      'TeamsCreate teams and choose their leads and members.',
      'HolidaysThe holiday list the Scheduler and My Calendar use.',
      'UsersPM and SuperAdmin onlyAccounts, their roles and passwords.',
      'System ConfigSuperAdmin onlySystem settings, such as members per day.',
      'RolesSuperAdmin onlyWhich modules each role can open.',
      'Audit logWho did what, and when.',
    ])
    // Only the selected role's checkboxes are on screen.
    expect(screen.getAllByRole('checkbox')).toHaveLength(9)
    expect(screen.queryByRole('checkbox', { name: 'PM can access Scheduler' })).not.toBeInTheDocument()
    expect(box('Lead', 'Scheduler')).toHaveAccessibleDescription('See the schedule of your own team and of teams you lead.')
  })

  it('ticks what each role holds', async () => {
    const user = userEvent.setup()
    mockApi(rolesServer().routes)
    await openPage()

    await pick(user, 'PM')
    for (const module of ['Holidays', 'Scheduler', 'Manage Scheduler', 'Teams', 'Users', 'Audit log']) expect(box('PM', module)).toBeChecked()
    for (const module of ['System Config', 'Roles']) expect(box('PM', module)).not.toBeChecked()
    await pick(user, 'Lead')
    expect(box('Lead', 'Scheduler')).toBeChecked()
    expect(box('Lead', 'Manage Scheduler')).toBeChecked()
    expect(box('Lead', 'Holidays')).not.toBeChecked()
    expect(box('Lead', 'Audit log')).not.toBeChecked()
    await pick(user, 'Member')
    expect(box('Member', 'Holidays')).toBeChecked()
    expect(box('Member', 'Teams')).toBeChecked()
    expect(box('Member', 'Audit log')).not.toBeChecked()
    expect(box('Member', 'Scheduler')).not.toBeChecked()
  })

  it('shows only the user count in the detail header, with no locked, built-in or custom label', async () => {
    const user = userEvent.setup()
    mockApi(withCashier(1).routes)
    await openPage()

    expect(screen.getByText('1 user')).toBeInTheDocument()
    await pick(user, 'Cashier')
    expect(screen.getByText('1 user')).toBeInTheDocument()
    await pick(user, 'PM')
    expect(screen.getByText('1 user')).toBeInTheDocument()
    expect(screen.queryByText(/Locked|Built-in|custom role/)).not.toBeInTheDocument()
  })

  it('shows the SuperAdmin checklist checked and disabled', async () => {
    const user = userEvent.setup()
    const api = mockApi(rolesServer().routes)
    await openPage()

    for (const module of ['Holidays', 'Scheduler', 'Manage Scheduler', 'Teams', 'Users', 'System Config', 'Roles', 'Audit log']) {
      expect(box('SuperAdmin', module)).toBeChecked()
      expect(box('SuperAdmin', module)).toBeDisabled()
    }
    expect(screen.queryByText('SuperAdmin only')).not.toBeInTheDocument() // always ticked, not "SuperAdmin only"

    await user.click(box('SuperAdmin', 'Roles'))
    expect(box('SuperAdmin', 'Roles')).toBeChecked()
    expect(save()).toBeDisabled()
    expect(api.callsTo(SAVE)).toHaveLength(0)
  })

  it('keeps Save and Discard disabled until something changes', async () => {
    const user = userEvent.setup()
    mockApi(rolesServer().routes)
    await openPage()
    await pick(user, 'Lead')

    expect(save()).toBeDisabled()
    expect(discard()).toBeDisabled()

    await user.click(box('Lead', 'Teams'))
    expect(save()).toBeEnabled()
    expect(discard()).toBeEnabled()

    await user.click(box('Lead', 'Teams')) // back to what is stored
    expect(save()).toBeDisabled()
  })

  it('marks changed rows and roles with text, not only colour, and clears the marks when an edit is undone', async () => {
    const user = userEvent.setup()
    mockApi(rolesServer().routes)
    await openPage()
    await pick(user, 'Lead')

    expect(screen.queryByText('Changed')).not.toBeInTheDocument()
    expect(screen.queryByText('Unsaved changes')).not.toBeInTheDocument()

    await user.click(box('Lead', 'Teams'))
    await user.click(box('Lead', 'Scheduler'))

    expect(screen.getAllByText('Changed')).toHaveLength(2)
    expect(within(roleItem('Lead')).getByText('Unsaved changes')).toBeInTheDocument()
    expect(within(roleItem('PM')).queryByText('Unsaved changes')).not.toBeInTheDocument()
    expect(screen.getByText('3 users · unsaved changes')).toBeInTheDocument()
    expect(roleItem('Lead')).toHaveTextContent('3 users · 2 of 9 modules') // Reports on, Products off

    await user.click(box('Lead', 'Teams'))
    await user.click(box('Lead', 'Scheduler'))

    expect(screen.queryByText('Changed')).not.toBeInTheDocument()
    expect(within(roleItem('Lead')).queryByText('Unsaved changes')).not.toBeInTheDocument()
  })

  it('keeps a draft when another role is selected and back, and flags it in the list meanwhile', async () => {
    const user = userEvent.setup()
    mockApi(rolesServer().routes)
    await openPage()
    await pick(user, 'Lead')
    await user.click(box('Lead', 'Teams'))

    await pick(user, 'PM')

    expect(screen.getByRole('heading', { name: 'PM', level: 2 })).toBeInTheDocument()
    expect(within(roleItem('Lead')).getByText('Unsaved changes')).toBeInTheDocument()
    expect(roleItem('Lead')).toHaveTextContent('3 users · 3 of 9 modules') // the draft is counted
    expect(save()).toBeEnabled()

    await pick(user, 'Lead')

    expect(box('Lead', 'Teams')).toBeChecked()
    expect(screen.getAllByText('Changed')).toHaveLength(1)
  })

  it('sends one PUT with only the changed roles when two roles are edited, then says how many were saved', async () => {
    const user = userEvent.setup()
    const server = rolesServer()
    const api = mockApi(server.routes)
    await openPage()

    await pick(user, 'Lead')
    await user.click(box('Lead', 'Teams'))
    await pick(user, 'Member')
    await user.click(box('Member', 'Manage Scheduler'))
    await user.click(save())

    expect(await screen.findByText('Saved 2 roles.')).toBeInTheDocument()
    expect(api.callsTo(SAVE)).toHaveLength(1)
    expect(api.callsTo(SAVE)[0].body).toEqual({
      roles: [
        { name: 'Lead', permissions: ['calendar_view', 'calendar_manage', 'teams'] },
        { name: 'Member', permissions: ['calendar_manage', 'teams', 'holidays'] },
      ],
    })
    expect(save()).toBeDisabled()
    expect(screen.queryByText('Changed')).not.toBeInTheDocument()
    expect(screen.queryByText('Unsaved changes')).not.toBeInTheDocument()
    await pick(user, 'Lead')
    expect(box('Lead', 'Teams')).toBeChecked()
  })

  it('sends the permissions in registry order whatever order the boxes were ticked in', async () => {
    const user = userEvent.setup()
    const api = mockApi(rolesServer().routes)
    await openPage()
    await pick(user, 'Member')

    await user.click(box('Member', 'Manage Scheduler'))
    await user.click(box('Member', 'Scheduler'))
    await user.click(save())

    await screen.findByText(/^Saved \d+ roles?\.$/)
    expect((api.callsTo(SAVE)[0].body as { roles: RoleUpdate[] }).roles).toEqual([
      { name: 'Member', permissions: ['calendar_view', 'calendar_manage', 'teams', 'holidays'] },
    ])
  })

  it('says "Saved 1 role." for one role and can save a role that was emptied', async () => {
    const user = userEvent.setup()
    const api = mockApi(rolesServer().routes)
    await openPage()
    await pick(user, 'Member')

    await user.click(box('Member', 'Holidays'))
    await user.click(box('Member', 'Teams'))
    await user.click(save())

    expect(await screen.findByText('Saved 1 role.')).toBeInTheDocument()
    expect(api.callsTo(SAVE)[0].body).toEqual({ roles: [{ name: 'Member', permissions: [] }] })
    expect(box('Member', 'Holidays')).not.toBeChecked()
    expect(roleItem('Member')).toHaveTextContent('0 of 9 modules')
  })

  it('saves when Enter is pressed on a checkbox, and sends nothing when nothing changed', async () => {
    const user = userEvent.setup()
    const api = mockApi(rolesServer().routes)
    await openPage()
    await pick(user, 'Lead')

    box('Lead', 'Teams').focus()
    await user.keyboard('{Enter}')
    expect(api.callsTo(SAVE)).toHaveLength(0)

    await user.keyboard(' ') // Space ticks the focused checkbox
    expect(box('Lead', 'Teams')).toBeChecked()
    await user.keyboard('{Enter}')

    expect(await screen.findByText('Saved 1 role.')).toBeInTheDocument()
    expect(api.callsTo(SAVE)).toHaveLength(1)
  })

  it('Discard puts every edit back, on every role', async () => {
    const user = userEvent.setup()
    const api = mockApi(rolesServer().routes)
    await openPage()
    await pick(user, 'Lead')
    await user.click(box('Lead', 'Teams'))
    await pick(user, 'PM')
    await user.click(box('PM', 'Holidays'))

    await user.click(discard())

    expect(box('PM', 'Holidays')).toBeChecked()
    await pick(user, 'Lead')
    expect(box('Lead', 'Teams')).not.toBeChecked()
    expect(screen.queryByText('Unsaved changes')).not.toBeInTheDocument()
    expect(save()).toBeDisabled()
    expect(api.callsTo(SAVE)).toHaveLength(0)
  })

  it('disables the buttons and sends a single request while a save is in flight', async () => {
    const user = userEvent.setup()
    const api = mockApi(rolesServer().routes)
    const original = vi.mocked(fetch).getMockImplementation()!
    let finish: () => void = () => {}
    vi.mocked(fetch).mockImplementation(async (input, init) => {
      if (init?.method === 'PUT') await new Promise<void>((resolve) => (finish = resolve))
      return original(input, init)
    })
    await openPage()
    await pick(user, 'Lead')
    await user.click(box('Lead', 'Teams'))

    await user.click(save())
    await waitFor(() => expect(save()).toBeDisabled())
    expect(discard()).toBeDisabled()
    await user.click(box('Lead', 'Holidays')) // ignored while saving
    expect(box('Lead', 'Holidays')).not.toBeChecked()
    finish()

    expect(await screen.findByText('Saved 1 role.')).toBeInTheDocument()
    expect(api.callsTo(SAVE)).toHaveLength(1)
  })

  describe('scrolling', () => {
    it('scrolls the role list and the checklist inside their cards, with the detail header outside the scroll area', async () => {
      const user = userEvent.setup()
      mockApi(rolesServer().routes)
      await openPage()
      await pick(user, 'Lead')

      // jsdom cannot measure layout: these classes carry the max-height and overflow rules in global.css.
      expect(roleList()).toHaveClass('roles-list')
      expect(roleList().closest('.roles-panel')).toBeInTheDocument()
      expect(modules('Lead')).toHaveClass('roles-detail__body')
      expect(modules('Lead').closest('.roles-panel')).toBeInTheDocument()
      expect(modules('Lead')).not.toContainElement(screen.getByRole('heading', { name: 'Lead', level: 2 }))
      expect(modules('Lead')).toContainElement(box('Lead', 'Teams'))
    })

    it('needs no tabindex where the scroll area holds something focusable, and takes focus where it does not', async () => {
      const user = userEvent.setup()
      mockApi(rolesServer().routes)
      await openPage()

      // SuperAdmin: every checkbox is disabled, so the region itself must be focusable to be scrollable by keyboard.
      expect(modules('SuperAdmin')).toHaveAttribute('tabindex', '0')
      await pick(user, 'Lead')
      expect(modules('Lead')).not.toHaveAttribute('tabindex') // has enabled checkboxes
      expect(roleList()).not.toHaveAttribute('tabindex') // has buttons
    })
  })

  describe('server errors', () => {
    it('shows an error naming the right role, using the index of the roles that were sent', async () => {
      const user = userEvent.setup()
      const server = rolesServer()
      mockApi({
        ...server.routes,
        [SAVE]: () => jsonResponse(400, { errors: { 'roles[1].permissions': ["Unknown permission 'x'."] } }),
      })
      await openPage()
      await pick(user, 'Lead')
      await user.click(box('Lead', 'Teams')) // sent as roles[0]
      await pick(user, 'Member')
      await user.click(box('Member', 'Manage Scheduler')) // sent as roles[1]

      await user.click(save())

      const errors = await screen.findByRole('list', { name: 'Role errors' })
      expect(errors).toHaveTextContent("Member: Unknown permission 'x'.")
      expect(errors).not.toHaveTextContent('Lead')
      expect(box('Member', 'Manage Scheduler')).toHaveAttribute('aria-invalid', 'true')
      expect(box('Member', 'Manage Scheduler')).toHaveAccessibleDescription(
        "Assign people, auto-assign and record days off in teams you lead. Includes Scheduler. Member: Unknown permission 'x'.",
      )
      expect(screen.getByText("Could not save Member: Unknown permission 'x'.")).toBeInTheDocument() // in the detail card too
      expect(screen.queryByRole('alert')).not.toBeInTheDocument() // every problem is shown next to its role
      await pick(user, 'Lead')
      expect(box('Lead', 'Teams')).not.toHaveAttribute('aria-invalid')
      expect(box('Lead', 'Teams')).toBeChecked() // edits are kept for a retry
      expect(screen.queryByText(/^Could not save Lead/)).not.toBeInTheDocument()
    })

    it('selects the role that failed to save when another role was on screen, so the error is not hidden', async () => {
      const user = userEvent.setup()
      mockApi({
        ...rolesServer().routes,
        [SAVE]: () => jsonResponse(400, { errors: { 'roles[1].permissions': ['Nope.'] } }),
      })
      await openPage()
      await pick(user, 'Lead')
      await user.click(box('Lead', 'Teams')) // roles[0]
      await pick(user, 'Member')
      await user.click(box('Member', 'Manage Scheduler')) // roles[1]
      await pick(user, 'PM') // neither role is on screen when saving

      await user.click(save())

      expect(await screen.findByRole('list', { name: 'Role errors' })).toHaveTextContent('Member: Nope.')
      expect(roleItem('Member')).toHaveAttribute('aria-current', 'true')
      expect(screen.getByText('Could not save Member: Nope.')).toBeInTheDocument()
      expect(box('Member', 'Manage Scheduler')).toHaveAttribute('aria-invalid', 'true')
    })

    it('stays on the selected role when that role is one that failed', async () => {
      const user = userEvent.setup()
      mockApi({
        ...rolesServer().routes,
        [SAVE]: () => jsonResponse(400, { errors: { 'roles[0].permissions': ['A.'], 'roles[1].permissions': ['B.'] } }),
      })
      await openPage()
      await pick(user, 'Lead')
      await user.click(box('Lead', 'Teams'))
      await pick(user, 'Member')
      await user.click(box('Member', 'Manage Scheduler'))

      await user.click(save())

      await screen.findByRole('list', { name: 'Role errors' })
      expect(roleItem('Member')).toHaveAttribute('aria-current', 'true')
      expect(screen.getByText('Could not save Member: B.')).toBeInTheDocument()
    })

    it('maps a role-name error to that role too, and clears it when that role is edited', async () => {
      const user = userEvent.setup()
      mockApi({
        ...rolesServer().routes,
        [SAVE]: () => jsonResponse(400, { errors: { 'roles[0].name': ['Role not found.'] } }),
      })
      await openPage()
      await pick(user, 'PM')
      await user.click(box('PM', 'Holidays'))
      await user.click(save())
      expect(await screen.findByRole('list', { name: 'Role errors' })).toHaveTextContent('PM: Role not found.')

      await user.click(box('PM', 'Holidays'))

      expect(screen.queryByRole('list', { name: 'Role errors' })).not.toBeInTheDocument()
    })

    it.each([
      ['an unmapped 400', () => jsonResponse(400, { errors: { roles: ['Provide at least one role to update.'] } }), /provide at least one role/i],
      ['a 400 with no errors', () => jsonResponse(400, {}), /could not save the roles/i],
      ['a server error', () => jsonResponse(500, { title: 'Boom' }), /could not save the roles/i],
      [
        'a network failure',
        () => {
          throw new TypeError('Failed to fetch')
        },
        /could not save the roles/i,
      ],
    ])('shows a form-level alert for %s and keeps the edits', async (_name, respond, message) => {
      const user = userEvent.setup()
      mockApi({ ...rolesServer().routes, [SAVE]: respond })
      await openPage()
      await pick(user, 'Lead')
      await user.click(box('Lead', 'Teams'))

      await user.click(save())

      expect(await screen.findByRole('alert')).toHaveTextContent(message)
      expect(screen.queryByText(/^Saved \d+ roles?\.$/)).not.toBeInTheDocument()
      expect(box('Lead', 'Teams')).toBeChecked()
      expect(save()).toBeEnabled()
    })

    it('clears the alert as soon as something is edited, and a retry can succeed', async () => {
      const user = userEvent.setup()
      let fail = true
      const server = rolesServer()
      mockApi({
        ...server.routes,
        [SAVE]: (request: MockRequest) => (fail ? jsonResponse(500, {}) : server.routes[SAVE](request)),
      })
      await openPage()
      await pick(user, 'Lead')
      await user.click(box('Lead', 'Teams'))
      await user.click(save())
      await screen.findByRole('alert')

      fail = false
      await user.click(box('Lead', 'Holidays'))
      expect(screen.queryByRole('alert')).not.toBeInTheDocument()
      await user.click(save())

      expect(await screen.findByText('Saved 1 role.')).toBeInTheDocument()
    })
  })

  describe('loading', () => {
    it('shows an alert when the roles cannot be loaded', async () => {
      mockApi({ ...signedIn('SuperAdmin'), [ROLES]: () => jsonResponse(500, {}) })

      renderApp('/roles')

      expect(await screen.findByRole('alert')).toHaveTextContent('Could not load roles.')
      expect(screen.queryByRole('list', { name: 'Roles' })).not.toBeInTheDocument()
    })
  })

  describe('the signed-in user\'s own grants', () => {
    /**
     * A user who holds the PM role and also reaches Roles through another role (SuperAdmin), with /auth/me answering from a
     * variable the test can change. The mock keeps 'roles' in the profile whatever PM is saved with.
     */
    function pmWithRoles() {
      let permissions: PermissionKey[] = ['holidays', 'calendar_view', 'calendar_manage', 'teams', 'users', 'roles']
      const server = rolesServer()
      const api = mockApi({
        ...server.routes,
        'GET /api/auth/me': () => ({ id: 'u1', username: 'pm', fullName: 'Test PM', roles: ['PM'], permissions }),
        [SAVE]: (request: MockRequest) => {
          const sent = (request.body as { roles: RoleUpdate[] }).roles.find((r) => r.name === 'PM')
          if (sent) permissions = [...sent.permissions, 'roles']
          return server.routes[SAVE](request)
        },
      })
      localStorage.setItem('tm.token', 'test-token')
      return api
    }

    it('re-reads /api/auth/me after saving a change to a role the user holds, so the menu follows', async () => {
      const user = userEvent.setup()
      const api = pmWithRoles()
      renderApp('/roles')
      await screen.findByRole('list', { name: 'Roles' })
      const nav = screen.getByRole('navigation', { name: 'Main' })
      expect(within(nav).getByRole('link', { name: 'Users' })).toBeInTheDocument()
      expect(api.callsTo('GET /api/auth/me')).toHaveLength(1)

      await pick(user, 'PM')
      await user.click(box('PM', 'Users'))
      await user.click(save())

      await screen.findByText(/^Saved \d+ roles?\.$/)
      await waitFor(() => expect(api.callsTo('GET /api/auth/me')).toHaveLength(2))
      await waitFor(() => expect(within(nav).queryByRole('link', { name: 'Users' })).not.toBeInTheDocument())
      expect(within(nav).getByRole('link', { name: 'Roles' })).toBeInTheDocument()
    })

    it('does not re-read the profile when only another role changed', async () => {
      const user = userEvent.setup()
      const api = pmWithRoles()
      renderApp('/roles')
      await screen.findByRole('list', { name: 'Roles' })

      await pick(user, 'Lead')
      await user.click(box('Lead', 'Teams'))
      await user.click(save())

      await screen.findByText(/^Saved \d+ roles?\.$/)
      expect(api.callsTo('GET /api/auth/me')).toHaveLength(1)
    })
  })
})

describe('RolesPage SuperAdmin-only modules', () => {
  it('shows System Config and Roles disabled, unticked and marked "SuperAdmin only" for every other role', async () => {
    const user = userEvent.setup()
    const api = mockApi(rolesServer().routes)
    await openPage()

    for (const role of ['PM', 'Lead', 'Member']) {
      await pick(user, role)
      for (const module of ['System Config', 'Roles']) {
        expect(box(role, module)).toBeDisabled()
        expect(box(role, module)).not.toBeChecked()
        expect(box(role, module)).toHaveAttribute('title', 'SuperAdmin only')
        await user.click(box(role, module))
        expect(box(role, module)).not.toBeChecked()
      }
      // The cue is a pill next to the two reserved labels, not on the other modules.
      expect(within(modules(role)).getAllByText('SuperAdmin only')).toHaveLength(2)
      // Users is reserved too, but for PM and SuperAdmin: the PM's box is live, every other role's is not.
      if (role === 'PM') expect(box(role, 'Users')).toBeEnabled()
      else expect(box(role, 'Users')).toBeDisabled()
    }
    expect(save()).toBeDisabled()
    expect(api.callsTo(SAVE)).toHaveLength(0)
  })

  it('puts the "SuperAdmin only" pill on the System Config and Roles rows and no other', async () => {
    const user = userEvent.setup()
    mockApi(rolesServer().routes)
    await openPage()
    await pick(user, 'Lead')

    for (const module of ['System Config', 'Roles']) expect(box('Lead', module).closest('li')).toHaveTextContent('SuperAdmin only')
    for (const module of ['Holidays', 'Scheduler', 'Manage Scheduler', 'Teams', 'Audit log'])
      expect(box('Lead', module).closest('li')).not.toHaveTextContent('SuperAdmin only')
  })

  it('marks Users "PM and SuperAdmin only": disabled and unticked for Lead, Member and custom roles, live for PM', async () => {
    const user = userEvent.setup()
    const server = rolesServer()
    server.matrix.roles.push(customRole('Head Cashier', { permissions: ['calendar_view'] }))
    const api = mockApi(server.routes)
    await openPage()

    for (const role of ['Lead', 'Member', 'Head Cashier']) {
      await pick(user, role)
      expect(box(role, 'Users')).toBeDisabled()
      expect(box(role, 'Users')).not.toBeChecked()
      expect(box(role, 'Users')).toHaveAttribute('title', 'PM and SuperAdmin only')
      expect(box(role, 'Users').closest('li')).toHaveTextContent('PM and SuperAdmin only')
      await user.click(box(role, 'Users'))
      expect(box(role, 'Users')).not.toBeChecked()
    }
    await pick(user, 'PM')
    expect(box('PM', 'Users')).toBeEnabled()
    expect(box('PM', 'Users')).toBeChecked()
    expect(box('PM', 'Users').closest('li')).not.toHaveTextContent('PM and SuperAdmin only')
    expect(save()).toBeDisabled()
    expect(api.callsTo(SAVE)).toHaveLength(0)
  })

  it('never shows a reserved module as ticked for another role, even if the server listed one', async () => {
    const user = userEvent.setup()
    const server = rolesServer()
    server.matrix.roles.find((r) => r.name === 'PM')!.permissions = ['holidays', 'system_config']
    mockApi(server.routes)

    await openPage()
    await pick(user, 'PM')

    expect(box('PM', 'System Config')).not.toBeChecked()
    expect(box('PM', 'Holidays')).toBeChecked()
    expect(roleItem('PM')).toHaveTextContent('1 of 9 modules')
  })
})

describe('RolesPage when someone else saved first', () => {
  it('keeps the edits, says so, and refreshes the baseline so a retry does not blindly overwrite', async () => {
    const user = userEvent.setup()
    const server = rolesServer()
    let first = true
    const api = mockApi({
      ...server.routes,
      [SAVE]: (request: MockRequest) => {
        if (first) {
          first = false
          // The other administrator took Manage Scheduler from Lead meanwhile.
          server.matrix.roles.find((r) => r.name === 'Lead')!.permissions = ['calendar_view']
          return jsonResponse(409, { title: 'These roles were changed by someone else. Reload and try again.' })
        }
        return server.routes[SAVE](request)
      },
    })
    await openPage()
    await pick(user, 'Lead')
    await user.click(box('Lead', 'Teams'))

    await user.click(save())

    expect(await screen.findByRole('alert')).toHaveTextContent('Someone else changed roles. Review and save again.')
    await waitFor(() => expect(api.callsTo(ROLES)).toHaveLength(2)) // the matrix was fetched again
    expect(box('Lead', 'Teams')).toBeChecked() // the edit is still on screen
    // Against the fresh baseline Lead's Manage Scheduler box now differs too, so it is marked and the retry shows what it would restore.
    await waitFor(() => expect(screen.getAllByText('Changed')).toHaveLength(2))
    expect(box('Lead', 'Manage Scheduler')).toBeChecked()
    expect(save()).toBeEnabled()

    await user.click(save())

    expect(await screen.findByText('Saved 1 role.')).toBeInTheDocument()
    expect(api.callsTo(SAVE)).toHaveLength(2)
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })
})

describe('RolesPage access', () => {
  it.each(['Lead', 'Member'] as const)('denies %s the page', async (role) => {
    const api = mockApi({ ...signedIn(role), [ROLES]: () => rolesMatrix() })

    renderApp('/roles')

    expect(await screen.findByRole('heading', { name: 'Access denied' })).toBeInTheDocument()
    expect(api.callsTo(ROLES)).toHaveLength(0)
  })

  it('puts a Roles link after System Config in the superadmin navigation', async () => {
    mockApi(rolesServer().routes)

    renderApp('/roles')

    const nav = await screen.findByRole('navigation', { name: 'Main' })
    const links = within(nav).getAllByRole('link').map((link) => link.textContent)
    expect(links.indexOf('Roles')).toBe(links.indexOf('System Config') + 1)
    expect(within(nav).getByRole('link', { name: 'Roles' })).toHaveAttribute('href', '/roles')
  })
})

const CREATE = 'POST /api/admin/roles'

describe('RolesPage add role', () => {
  it('adds a role, selects it and shows its checklist with nothing ticked', async () => {
    const server = rolesServer()
    mockApi({
      ...server.routes,
      [CREATE]: (request: MockRequest) => {
        server.matrix.roles.push(customRole((request.body as { name: string }).name))
        return server.matrix
      },
    })
    const user = userEvent.setup()
    await openPage()

    await user.click(screen.getByRole('button', { name: 'Add role' }))
    const dialog = await screen.findByRole('dialog', { name: 'Add a role' })
    await user.type(within(dialog).getByLabelText('Role name'), '  Cashier ')
    await user.click(within(dialog).getByRole('button', { name: 'Add role' }))

    expect(await screen.findByText('Role added.')).toBeInTheDocument()
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    expect(box('Cashier', 'Scheduler')).not.toBeChecked()
    expect(box('Cashier', 'Scheduler')).toBeEnabled()
    expect(box('Cashier', 'System Config')).toBeDisabled() // reserved, like every non-SuperAdmin role
    expect(screen.getByRole('heading', { name: 'Cashier', level: 2 })).toBeInTheDocument()
    expect(roleItem('Cashier')).toHaveAttribute('aria-current', 'true')
    expect(roleItem('SuperAdmin')).not.toHaveAttribute('aria-current')
    expect(roleItem('Cashier')).toHaveTextContent('0 users · 0 of 9 modules')
    expect(screen.getByText('0 users')).toBeInTheDocument()
  })

  it('shows the name error under the field and keeps the dialog open', async () => {
    mockApi({
      ...rolesServer().routes,
      [CREATE]: () => jsonResponse(400, { errors: { name: ['A role with this name already exists.'] } }),
    })
    const user = userEvent.setup()
    await openPage()

    await user.click(screen.getByRole('button', { name: 'Add role' }))
    const dialog = await screen.findByRole('dialog', { name: 'Add a role' })
    await user.type(within(dialog).getByLabelText('Role name'), 'Lead')
    await user.click(within(dialog).getByRole('button', { name: 'Add role' }))

    expect(await within(dialog).findByText('A role with this name already exists.')).toBeInTheDocument()
    expect(within(dialog).getByLabelText('Role name')).toBeInvalid()
  })

  it('shows a server message that is not about the name at the top of the dialog', async () => {
    mockApi({
      ...rolesServer().routes,
      [CREATE]: () => jsonResponse(409, { title: 'These roles were changed by someone else. Reload and try again.' }),
    })
    const user = userEvent.setup()
    await openPage()

    await user.click(screen.getByRole('button', { name: 'Add role' }))
    const dialog = await screen.findByRole('dialog', { name: 'Add a role' })
    await user.type(within(dialog).getByLabelText('Role name'), 'Cashier')
    await user.click(within(dialog).getByRole('button', { name: 'Add role' }))

    expect(await within(dialog).findByRole('alert')).toHaveTextContent('These roles were changed by someone else. Reload and try again.')
  })

  it('returns focus to the Add role button on Cancel', async () => {
    mockApi(rolesServer().routes)
    const user = userEvent.setup()
    await openPage()
    const button = screen.getByRole('button', { name: 'Add role' })

    await user.click(button)
    const dialog = await screen.findByRole('dialog', { name: 'Add a role' })
    await user.click(within(dialog).getByRole('button', { name: 'Cancel' }))

    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    expect(button).toHaveFocus()
  })

  it('disables Add role while the matrix has unsaved ticks and says why', async () => {
    mockApi(rolesServer().routes)
    const user = userEvent.setup()
    await openPage()
    expect(screen.getByRole('button', { name: 'Add role' })).toBeEnabled()

    await pick(user, 'Lead')
    await user.click(box('Lead', 'Holidays'))

    expect(screen.getByRole('button', { name: 'Add role' })).toBeDisabled()
    expect(screen.getByText('Save or discard your changes before adding or deleting roles.')).toBeInTheDocument()

    await user.click(discard())
    expect(screen.getByRole('button', { name: 'Add role' })).toBeEnabled()
  })
})

const DELETE = 'DELETE /api/admin/roles/Cashier'

function withCashier(userCount = 0) {
  const server = rolesServer()
  server.matrix.roles.push(customRole('Cashier', { permissions: ['calendar_view'], userCount }))
  return server
}

describe('RolesPage element ids for a role name with spaces', () => {
  /** Every aria-describedby token must name an element that exists, and no id may contain whitespace. */
  function expectWellFormedIds() {
    const ids = Array.from(document.querySelectorAll('[id]')).map((element) => element.id)
    expect(ids.filter((id) => /\s/.test(id))).toEqual([])
    expect(new Set(ids).size).toBe(ids.length)
    const described = Array.from(document.querySelectorAll('[aria-describedby]'))
    expect(described.length).toBeGreaterThan(0)
    for (const element of described)
      for (const token of element.getAttribute('aria-describedby')!.split(/\s+/).filter(Boolean))
        expect(document.getElementById(token), `aria-describedby token "${token}"`).not.toBeNull()
  }

  function headCashierServer() {
    const server = rolesServer()
    server.matrix.roles.push(customRole('Head Cashier', { permissions: ['calendar_view'] }))
    return server
  }

  it('builds ids from the role position, so a name with a space links the module descriptions and the save error', async () => {
    const user = userEvent.setup()
    mockApi({
      ...headCashierServer().routes,
      // Head Cashier is the only changed role, so it is roles[0] in the request.
      [SAVE]: () => jsonResponse(400, { errors: { 'roles[0].permissions': ['Nope.'] } }),
    })
    await openPage()
    await pick(user, 'Head Cashier')
    expectWellFormedIds()
    expect(box('Head Cashier', 'Scheduler')).toHaveAccessibleDescription('See the schedule of your own team and of teams you lead.')

    await user.click(box('Head Cashier', 'Teams'))
    await user.click(save())

    expect(await screen.findByRole('list', { name: 'Role errors' })).toHaveTextContent('Head Cashier: Nope.')
    expect(box('Head Cashier', 'Teams')).toHaveAccessibleDescription('Create teams and choose their leads and members. Head Cashier: Nope.')
    expectWellFormedIds()
  })
})

describe('RolesPage delete', () => {
  it('offers Delete on a custom role only', async () => {
    const user = userEvent.setup()
    mockApi(withCashier().routes)
    await openPage()

    for (const builtIn of ['SuperAdmin', 'PM', 'Lead', 'Member']) {
      await pick(user, builtIn)
      expect(screen.queryByRole('button', { name: `Delete ${builtIn}` })).not.toBeInTheDocument()
    }
    await pick(user, 'Cashier')
    expect(screen.getByRole('button', { name: 'Delete Cashier' })).toBeEnabled()
  })

  it('deletes an empty role after a confirmation', async () => {
    const server = withCashier(0)
    mockApi({
      ...server.routes,
      [DELETE]: () => {
        server.matrix.roles = server.matrix.roles.filter((r) => r.name !== 'Cashier')
        return server.matrix
      },
    })
    const user = userEvent.setup()
    await openPage()
    await pick(user, 'Cashier')

    await user.click(screen.getByRole('button', { name: 'Delete Cashier' }))
    const dialog = await screen.findByRole('dialog', { name: 'Delete Cashier?' })
    await user.click(within(dialog).getByRole('button', { name: 'Delete role' }))

    expect(await screen.findByText('Role deleted.')).toBeInTheDocument()
    expect(within(roleList()).queryByRole('button', { name: /^Cashier/ })).not.toBeInTheDocument()
    expect(roleItem('SuperAdmin')).toHaveAttribute('aria-current', 'true') // back to the first role
    expect(screen.getByRole('heading', { name: 'SuperAdmin', level: 2 })).toBeInTheDocument()
  })

  it('does not allow deleting a role that still has accounts, and says how many', async () => {
    const calls = mockApi(withCashier(3).routes)
    const user = userEvent.setup()
    await openPage()
    await pick(user, 'Cashier')

    await user.click(screen.getByRole('button', { name: 'Delete Cashier' }))
    const dialog = await screen.findByRole('dialog', { name: 'Delete Cashier?' })

    expect(within(dialog).getByText('3 accounts still have this role. Move them first.')).toBeInTheDocument()
    expect(within(dialog).getByRole('button', { name: 'Delete role' })).toBeDisabled()
    expect(calls.callsTo(DELETE)).toHaveLength(0)
  })

  it('uses the singular for one account', async () => {
    mockApi(withCashier(1).routes)
    const user = userEvent.setup()
    await openPage()
    await pick(user, 'Cashier')

    await user.click(screen.getByRole('button', { name: 'Delete Cashier' }))
    const dialog = await screen.findByRole('dialog', { name: 'Delete Cashier?' })

    expect(within(dialog).getByText('1 account still has this role. Move it first.')).toBeInTheDocument()
  })

  it('shows the server refusal when the count was stale', async () => {
    mockApi({
      ...withCashier(0).routes,
      [DELETE]: () => jsonResponse(409, { title: '1 account still has this role. Move it first.' }),
    })
    const user = userEvent.setup()
    await openPage()
    await pick(user, 'Cashier')

    await user.click(screen.getByRole('button', { name: 'Delete Cashier' }))
    const dialog = await screen.findByRole('dialog', { name: 'Delete Cashier?' })
    await user.click(within(dialog).getByRole('button', { name: 'Delete role' }))

    expect(await within(dialog).findByRole('alert')).toHaveTextContent('1 account still has this role. Move it first.')
  })

  it('disables Delete while the matrix has unsaved ticks', async () => {
    mockApi(withCashier().routes)
    const user = userEvent.setup()
    await openPage()

    await pick(user, 'Lead')
    await user.click(box('Lead', 'Holidays'))
    await pick(user, 'Cashier') // the draft is on Lead, the buttons are on Cashier

    expect(screen.getByRole('button', { name: 'Delete Cashier' })).toBeDisabled()
  })

  it('points the disabled Add and Delete buttons at the unsaved-changes hint', async () => {
    mockApi(withCashier().routes)
    const user = userEvent.setup()
    await openPage()
    await pick(user, 'Cashier')
    expect(screen.getByRole('button', { name: 'Add role' })).not.toHaveAttribute('aria-describedby')
    expect(screen.getByRole('button', { name: 'Delete Cashier' })).not.toHaveAttribute('aria-describedby')

    await pick(user, 'Lead')
    await user.click(box('Lead', 'Holidays'))
    await pick(user, 'Cashier')

    const hint = 'Save or discard your changes before adding or deleting roles.'
    expect(screen.getByRole('button', { name: 'Add role' })).toHaveAccessibleDescription(hint)
    expect(screen.getByRole('button', { name: 'Delete Cashier' })).toHaveAccessibleDescription(hint)
  })
})
