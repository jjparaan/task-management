import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { formatDateTime, todayInManila } from '@/shared/lib/format'
import { signedIn } from '@/shared/test/auth'
import { pickDate } from '@/shared/test/datePicker'
import { auditEntry, auditFilters, paged } from '@/shared/test/fixtures'
import { jsonResponse, mockApi } from '@/shared/test/mockApi'
import { renderApp } from '@/shared/test/render'
import type { AuditEntry } from './types'

const LIST = 'GET /api/admin/audit'
const FILTERS = 'GET /api/admin/audit/filters'

const page = (items: AuditEntry[], overrides: { total?: number; page?: number } = {}) => ({
  items,
  total: overrides.total ?? items.length,
  page: overrides.page ?? 1,
  pageSize: 25,
})

/** PM signed in, the filters and a list (default: one entry). */
function serve(items: AuditEntry[] = [auditEntry()], overrides: Record<string, () => unknown> = {}, total?: number) {
  return mockApi({
    ...signedIn('PM'),
    [FILTERS]: () => auditFilters(),
    [LIST]: (request) => page(items, { total, page: Number(request.url.searchParams.get('page') ?? 1) }),
    ...overrides,
  })
}

const lastParams = (api: ReturnType<typeof mockApi>) => {
  const calls = api.callsTo(LIST)
  return calls[calls.length - 1].url.searchParams
}
// Each entry is its own tbody of the log table (its row, plus the details row once opened).
const entries = () => Array.from(screen.getByRole('table', { name: 'Audit entries' }).querySelectorAll<HTMLElement>(':scope > tbody'))
const rowOf = (summary: string) => screen.getByText(summary).closest('tbody')!

const failedSignIn = () =>
  auditEntry({
    id: 'e9',
    actorId: null,
    actorName: null,
    area: 'SignIn',
    action: 'auth.login_failed',
    summary: 'Failed sign-in for "jdoe"',
    targetType: null,
    targetId: null,
    targetLabel: null,
    username: 'jdoe',
    ipAddress: '203.0.113.7',
  })

describe('AuditLogPage list', () => {
  it('shows the entries as given (newest first) with time, person, area badge and summary, asking for page 1 with no filters', async () => {
    const api = serve([
      auditEntry({ id: 'e2', at: '2026-12-18T05:00:00Z', actorName: 'Sam Santos', area: 'Calendar', summary: 'Assigned Ana Cruz' }),
      auditEntry({ id: 'e1', at: '2026-12-18T02:30:00Z', actorName: 'Test PM', area: 'Teams', summary: 'Added team Alpha' }),
    ])

    renderApp('/audit')

    expect(await screen.findByRole('heading', { name: 'Audit log' })).toBeInTheDocument()
    await screen.findByText('Assigned Ana Cruz')
    const rows = entries()
    expect(rows).toHaveLength(2)
    expect(rows[0]).toHaveTextContent('Assigned Ana Cruz')
    expect(rows[0]).toHaveTextContent('Sam Santos')
    expect(rows[0]).toHaveTextContent(formatDateTime('2026-12-18T05:00:00Z'))
    expect(within(rows[0]).getByText('Scheduler')).toHaveClass('badge')
    expect(rows[1]).toHaveTextContent('Added team Alpha')
    expect(rows[1]).toHaveTextContent('Test PM')
    expect(within(rows[1]).getByText('Teams')).toHaveClass('badge')
    expect([...lastParams(api).keys()]).toEqual(['page'])
    expect(lastParams(api).get('page')).toBe('1')
  })

  it('shows "Unknown" and the quoted username for a failed sign-in', async () => {
    serve([failedSignIn()])

    renderApp('/audit')

    const row = (await screen.findByText('Failed sign-in for "jdoe"')).closest('tbody')!
    expect(row).toHaveTextContent('Unknown')
    expect(row).toHaveTextContent('"jdoe"')
    expect(within(row).getByText('Sign in')).toHaveClass('badge')
  })

  it('shows "Unknown" for an entry with no person and no username', async () => {
    serve([auditEntry({ actorId: null, actorName: null, summary: 'Something happened' })])

    renderApp('/audit')

    expect((await screen.findByText('Something happened')).closest('tbody')).toHaveTextContent('Unknown')
  })

  it('shows the empty state', async () => {
    serve([])

    renderApp('/audit')

    expect(await screen.findByText('No entries match.')).toBeInTheDocument()
    expect(screen.queryByRole('table', { name: 'Audit entries' })).not.toBeInTheDocument()
  })

  it('shows an alert when the log cannot be loaded', async () => {
    serve([], { [LIST]: () => jsonResponse(500, { title: 'boom' }) })

    renderApp('/audit')

    expect(await screen.findByRole('alert')).toHaveTextContent('Could not load the audit log. Please try again.')
  })

  it('has no control that changes anything: only filters, details toggles and paging', async () => {
    serve([
      auditEntry({ summary: 'Edited team A', changes: [{ field: 'Name', before: 'A', after: 'B' }] }),
      auditEntry({ id: 'e2', summary: 'Plain entry' }),
    ], {}, 60)

    renderApp('/audit')
    await screen.findByText('Plain entry')

    const names = screen.getAllByRole('button').map((b) => b.getAttribute('aria-label') ?? b.textContent)
    expect(names.filter((n) => /save|delete|remove|add|edit|void|reset|create|purge|clear log/i.test(n ?? '') && !/^Details for/.test(n ?? ''))).toEqual([])
    expect(screen.queryByRole('textbox')).not.toBeInTheDocument() // searchbox only, no free-form editor
    expect(document.querySelector('form')).toBeNull()
  })
})

describe('AuditLogPage details', () => {
  const change = auditEntry({
    id: 'e3',
    summary: 'Edited account maria',
    area: 'Users',
    changes: [
      { field: 'Full name', before: 'Maria S.', after: 'Maria Santos' },
      { field: 'Role', before: null, after: 'Lead' },
      { field: 'Nickname', before: 'Mia', after: '' },
    ],
  })

  it('opens and closes the before and after table, showing "none" for an empty side', async () => {
    const user = userEvent.setup()
    serve([change])
    renderApp('/audit')
    const toggle = await screen.findByRole('button', { name: 'Details for Edited account maria' })
    expect(toggle).toHaveAttribute('aria-expanded', 'false')
    expect(screen.queryByRole('table', { name: /^Changes to/ })).not.toBeInTheDocument()

    await user.click(toggle)

    expect(toggle).toHaveAttribute('aria-expanded', 'true')
    const table = within(rowOf('Edited account maria')).getByRole('table')
    expect(within(table).getAllByRole('columnheader').map((h) => h.textContent)).toEqual(['Field', 'Before', 'After'])
    expect(within(table).getAllByRole('row').slice(1).map((r) => r.textContent)).toEqual([
      'Full nameMaria S.Maria Santos',
      'RolenoneLead',
      'NicknameMianone',
    ])
    // The phone CSS makes the table display:block, which drops native table semantics: the roles must be spelled out.
    expect(table).toHaveAttribute('role', 'table')
    expect(within(table).getAllByRole('rowheader').map((h) => h.textContent)).toEqual(['Full name', 'Role', 'Nickname'])
    expect(table.querySelectorAll('thead[role="rowgroup"], tbody[role="rowgroup"]')).toHaveLength(2)
    expect(table.querySelectorAll('td:not([role="cell"])')).toHaveLength(0)

    await user.click(toggle)

    expect(toggle).toHaveAttribute('aria-expanded', 'false')
    expect(screen.queryByRole('table', { name: /^Changes to/ })).not.toBeInTheDocument()
  })

  it('opens the sign-in details: username and IP address', async () => {
    const user = userEvent.setup()
    serve([failedSignIn()])
    renderApp('/audit')

    await user.click(await screen.findByRole('button', { name: 'Details for Failed sign-in for "jdoe"' }))

    const row = rowOf('Failed sign-in for "jdoe"')
    expect(within(row).getByText('Username').nextElementSibling).toHaveTextContent('jdoe')
    expect(within(row).getByText('IP address').nextElementSibling).toHaveTextContent('203.0.113.7')
    expect(within(row).queryByRole('table')).not.toBeInTheDocument()
  })

  it('gives an entry with nothing to show no details button', async () => {
    serve([auditEntry({ summary: 'Added holiday Rizal Day', area: 'Holidays', changes: [] })])

    renderApp('/audit')

    await screen.findByText('Added holiday Rizal Day')
    expect(screen.queryByRole('button', { name: /^Details for/ })).not.toBeInTheDocument()
  })

  it('keeps each entry open or closed on its own', async () => {
    const user = userEvent.setup()
    serve([
      auditEntry({ id: 'a', summary: 'Edit A', changes: [{ field: 'Name', before: '1', after: '2' }] }),
      auditEntry({ id: 'b', summary: 'Edit B', changes: [{ field: 'Name', before: '3', after: '4' }] }),
    ])
    renderApp('/audit')

    await user.click(await screen.findByRole('button', { name: 'Details for Edit B' }))

    expect(screen.getByRole('button', { name: 'Details for Edit A' })).toHaveAttribute('aria-expanded', 'false')
    expect(screen.getByRole('button', { name: 'Details for Edit B' })).toHaveAttribute('aria-expanded', 'true')
    expect(screen.getAllByRole('table', { name: /^Changes to/ })).toHaveLength(1)
  })
})

describe('AuditLogPage filters and paging', () => {
  const MANY = 60 // three pages of 25

  async function onPageTwo(user: ReturnType<typeof userEvent.setup>) {
    const api = serve([auditEntry()], {}, MANY)
    renderApp('/audit')
    await screen.findByText('Page 1 of 3')
    await user.click(screen.getByRole('button', { name: 'Next' }))
    await waitFor(() => expect(lastParams(api).get('page')).toBe('2'))
    await screen.findByText('Page 2 of 3')
    return api
  }

  it('offers the roles, users and areas from the filters endpoint, Role first and each with an All choice', async () => {
    serve()
    renderApp('/audit')

    const user = await screen.findByRole('combobox', { name: 'User' })
    await waitFor(() => expect(within(user).getAllByRole('option')).toHaveLength(3))
    expect(within(user).getAllByRole('option').map((o) => o.textContent)).toEqual(['All users', 'Test PM', 'Sam Santos'])
    const role = screen.getByRole('combobox', { name: 'Role' })
    expect(within(role).getAllByRole('option').map((o) => o.textContent)).toEqual(['All roles', 'PM', 'Lead'])
    expect(screen.queryByRole('combobox', { name: 'Person' })).not.toBeInTheDocument()
    // Role comes before User in the filter bar.
    expect(role.compareDocumentPosition(user) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
    const area = screen.getByRole('combobox', { name: 'Area' })
    expect(within(area).getAllByRole('option').map((o) => o.textContent)).toEqual([
      'All areas', 'Scheduler', 'Teams', 'Holidays', 'Users', 'Roles', 'Settings', 'Sign in',
    ])
  })

  it('shows the page count and moves between pages', async () => {
    const user = userEvent.setup()
    const api = serve([auditEntry()], {}, MANY)
    renderApp('/audit')

    expect(await screen.findByText('Page 1 of 3')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Previous' })).toBeDisabled()
    await user.click(screen.getByRole('button', { name: 'Next' }))

    expect(await screen.findByText('Page 2 of 3')).toBeInTheDocument()
    expect(lastParams(api).get('page')).toBe('2')
  })

  it('shows no pagination when everything fits one page', async () => {
    serve()
    renderApp('/audit')

    await screen.findByText('Edited team Alpha')
    expect(screen.queryByRole('navigation', { name: 'Pagination' })).not.toBeInTheDocument()
  })

  it('sends the user and returns to page 1', async () => {
    const user = userEvent.setup()
    const api = await onPageTwo(user)

    await user.selectOptions(screen.getByRole('combobox', { name: 'User' }), 'Sam Santos')

    await waitFor(() => expect(lastParams(api).get('actorId')).toBe('u2'))
    expect(lastParams(api).get('page')).toBe('1')
  })

  it('sends the role and returns to page 1', async () => {
    const user = userEvent.setup()
    const api = await onPageTwo(user)

    await user.selectOptions(screen.getByRole('combobox', { name: 'Role' }), 'Lead')

    await waitFor(() => expect(lastParams(api).get('role')).toBe('Lead'))
    expect(lastParams(api).get('page')).toBe('1')
  })

  describe('role and user narrow each other', () => {
    const team = () =>
      serve([auditEntry()], {
        [FILTERS]: () =>
          auditFilters({
            actors: [
              { id: 'u1', name: 'Test PM', roles: ['PM'] },
              { id: 'u2', name: 'Sam Santos', roles: ['Lead'] },
              { id: 'u3', name: 'Tess Tan', roles: ['Lead'] },
            ],
            roles: ['PM', 'Lead'],
          }),
      })
    const optionsOf = (name: string) => within(screen.getByRole('combobox', { name })).getAllByRole('option').map((o) => o.textContent)

    it('a role leaves only the users who hold it', async () => {
      const user = userEvent.setup()
      team()
      renderApp('/audit')
      await screen.findByRole('option', { name: 'Tess Tan' })

      await user.selectOptions(screen.getByRole('combobox', { name: 'Role' }), 'Lead')

      expect(optionsOf('User')).toEqual(['All users', 'Sam Santos', 'Tess Tan'])
      expect(optionsOf('Role')).toEqual(['All roles', 'PM', 'Lead'])

      await user.selectOptions(screen.getByRole('combobox', { name: 'Role' }), '')

      expect(optionsOf('User')).toEqual(['All users', 'Test PM', 'Sam Santos', 'Tess Tan'])
    })

    it('a user leaves only the roles that user holds, and All brings them back', async () => {
      const user = userEvent.setup()
      team()
      renderApp('/audit')
      await screen.findByRole('option', { name: 'Tess Tan' })

      await user.selectOptions(screen.getByRole('combobox', { name: 'User' }), 'Tess Tan')

      expect(optionsOf('Role')).toEqual(['All roles', 'Lead'])
      expect(optionsOf('User')).toEqual(['All users', 'Test PM', 'Sam Santos', 'Tess Tan'])

      await user.selectOptions(screen.getByRole('combobox', { name: 'User' }), '')

      expect(optionsOf('Role')).toEqual(['All roles', 'PM', 'Lead'])
    })

    it('keeps a chosen user when a role they hold is chosen', async () => {
      const user = userEvent.setup()
      const api = team()
      renderApp('/audit')
      await screen.findByRole('option', { name: 'Tess Tan' })
      await user.selectOptions(screen.getByRole('combobox', { name: 'User' }), 'Sam Santos')
      await waitFor(() => expect(lastParams(api).get('actorId')).toBe('u2'))

      await user.selectOptions(screen.getByRole('combobox', { name: 'Role' }), 'Lead')

      await waitFor(() => expect(lastParams(api).get('role')).toBe('Lead'))
      expect(lastParams(api).get('actorId')).toBe('u2')
      expect(screen.getByRole('combobox', { name: 'User' })).toHaveValue('u2')
    })

    it('sends role and user together', async () => {
      const user = userEvent.setup()
      const api = team()
      renderApp('/audit')
      await screen.findByRole('option', { name: 'Tess Tan' })

      await user.selectOptions(screen.getByRole('combobox', { name: 'Role' }), 'Lead')
      await user.selectOptions(screen.getByRole('combobox', { name: 'User' }), 'Tess Tan')

      await waitFor(() => expect(lastParams(api).get('actorId')).toBe('u3'))
      expect(lastParams(api).get('role')).toBe('Lead')
    })
  })

  it('sends the area and returns to page 1', async () => {
    const user = userEvent.setup()
    const api = await onPageTwo(user)

    await user.selectOptions(screen.getByRole('combobox', { name: 'Area' }), 'Calendar')

    await waitFor(() => expect(lastParams(api).get('area')).toBe('Calendar'))
    expect(lastParams(api).get('page')).toBe('1')
  })

  it('sends the search once typing pauses, trimmed, and returns to page 1', async () => {
    const user = userEvent.setup()
    const api = await onPageTwo(user)
    const callsBefore = api.callsTo(LIST).length

    await user.type(screen.getByRole('searchbox', { name: 'Search the log' }), ' vitamin ')
    expect(api.callsTo(LIST)).toHaveLength(callsBefore) // debounced: nine keystrokes, no request yet

    await waitFor(() => expect(lastParams(api).get('search')).toBe('vitamin'))
    expect(lastParams(api).get('page')).toBe('1')
    expect(api.callsTo(LIST)).toHaveLength(callsBefore + 1)
  })

  it('sends the From and To days (yyyy-MM-dd), returning to page 1 each time, and Clear removes them', async () => {
    const user = userEvent.setup()
    const api = await onPageTwo(user)
    const today = todayInManila()
    const firstOfMonth = `${today.slice(0, 8)}01`

    await pickDate(user, firstOfMonth, /^From/)

    await waitFor(() => expect(lastParams(api).get('from')).toBe(firstOfMonth))
    expect(lastParams(api).get('page')).toBe('1')
    expect(lastParams(api).get('to')).toBeNull()

    await user.click(screen.getByRole('button', { name: 'Next' }))
    await waitFor(() => expect(lastParams(api).get('page')).toBe('2'))
    await pickDate(user, today, /^To/)

    await waitFor(() => expect(lastParams(api).get('to')).toBe(today))
    expect(lastParams(api).get('page')).toBe('1')
    expect(lastParams(api).get('from')).toBe(firstOfMonth)

    await user.click(screen.getByRole('button', { name: 'Clear From' }))
    await waitFor(() => expect(lastParams(api).get('from')).toBeNull())
    expect(lastParams(api).get('to')).toBe(today)
    await user.click(screen.getByRole('button', { name: 'Clear To' }))
    // Back to the unfiltered key, which is cached, so the proof is the screen: both days are empty again.
    expect(screen.queryByRole('button', { name: 'Clear To' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Clear From' })).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: /^To/ })).toHaveTextContent('Pick a date')
    expect(screen.getByRole('button', { name: /^From/ })).toHaveTextContent('Pick a date')
  })

  it('keeps the other filters when one changes', async () => {
    const user = userEvent.setup()
    const api = serve()
    renderApp('/audit')
    await screen.findByRole('option', { name: 'Sam Santos' })

    await user.selectOptions(screen.getByRole('combobox', { name: 'User' }), 'Sam Santos')
    await user.selectOptions(screen.getByRole('combobox', { name: 'Area' }), 'Users')

    await waitFor(() => expect(lastParams(api).get('area')).toBe('Users'))
    expect(lastParams(api).get('actorId')).toBe('u2')
  })
})

describe('Audit log access', () => {
  it('puts an Audit log link last in the sidebar for a PM and opens the page', async () => {
    serve()
    renderApp('/audit')

    const nav = await screen.findByRole('navigation', { name: 'Main' })
    const links = within(nav).getAllByRole('link').map((a) => a.textContent)
    expect(links[links.length - 1]).toBe('Audit log')
    expect(within(nav).getByRole('link', { name: 'Audit log' })).toHaveAttribute('href', '/audit')
    expect(await screen.findByRole('heading', { name: 'Audit log' })).toBeInTheDocument()
  })

  it('shows the link to a role that was granted audit, even a Lead-like one', async () => {
    mockApi({ ...signedIn('Lead', 'Test Lead', ['calendar_view', 'audit']), [FILTERS]: () => auditFilters(), [LIST]: () => paged([]) })

    renderApp('/audit')

    expect(await screen.findByRole('link', { name: 'Audit log' })).toBeInTheDocument()
    expect(await screen.findByRole('heading', { name: 'Audit log' })).toBeInTheDocument()
  })

  it.each(['Lead', 'Member'] as const)('has no Audit log link for %s, and the page is refused without asking the server', async (role) => {
    const api = mockApi({ ...signedIn(role) })

    renderApp('/audit')

    expect(await screen.findByRole('heading', { name: 'Access denied' })).toBeInTheDocument()
    expect(screen.queryByRole('link', { name: 'Audit log' })).not.toBeInTheDocument()
    expect(api.callsTo(LIST)).toHaveLength(0)
    expect(api.callsTo(FILTERS)).toHaveLength(0)
  })
})

describe('AuditLogPage sorting', () => {
  it('asks the server for the clicked column, reverses on a second click and goes back to page 1', async () => {
    const user = userEvent.setup()
    const api = serve([auditEntry()], {}, 60)
    renderApp('/audit')
    await user.click(await screen.findByRole('button', { name: 'Next' }))
    await waitFor(() => expect(lastParams(api).get('page')).toBe('2'))
    expect(screen.getByRole('columnheader', { name: 'Audited On' })).toHaveAttribute('aria-sort', 'descending')

    await user.click(screen.getByRole('button', { name: 'Area' }))
    await waitFor(() => expect(lastParams(api).get('sort')).toBe('area'))
    expect(lastParams(api).get('dir')).toBe('asc')
    expect(lastParams(api).get('page')).toBe('1')

    await user.click(screen.getByRole('button', { name: 'Area' }))
    await waitFor(() => expect(lastParams(api).get('dir')).toBe('desc'))
    expect(screen.getByRole('columnheader', { name: 'Area' })).toHaveAttribute('aria-sort', 'descending')
  })
})
