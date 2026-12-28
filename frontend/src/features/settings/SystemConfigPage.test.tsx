import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import type { SettingUpdate, SystemSetting } from './types'
import { formatLocalDateTime } from '@/shared/lib/format'
import { signedIn } from '@/shared/test/auth'
import { systemSetting, systemSettings } from '@/shared/test/fixtures'
import { jsonResponse, mockApi } from '@/shared/test/mockApi'
import type { MockRequest } from '@/shared/test/mockApi'
import { renderApp } from '@/shared/test/render'

const SETTINGS = 'GET /api/admin/settings'
const SAVE = 'PUT /api/admin/settings'
const ADD = 'POST /api/admin/settings'

/** An in-memory API: GET lists, PUT applies the sent rows and returns the full list, POST adds a row (sorted). */
function settingsServer(initial: SystemSetting[] = systemSettings()) {
  const rows = initial.map((row) => ({ ...row }))
  return {
    rows,
    routes: {
      ...signedIn('SuperAdmin'),
      [SETTINGS]: () => rows,
      [SAVE]: (request: MockRequest) => {
        for (const item of (request.body as { items: SettingUpdate[] }).items) {
          const row = rows.find((r) => r.id === item.id)!
          row.value = item.value
          row.remarks = item.remarks
          row.modifiedOn = '2026-12-07T10:00:00Z'
        }
        return rows
      },
      [ADD]: (request: MockRequest) => {
        const input = request.body as { name: string; value: string; remarks: string | null }
        const created = systemSetting({ id: 'new1', ...input, name: input.name.toLowerCase(), modifiedOn: '2026-12-07T10:00:00Z' })
        rows.push(created)
        rows.sort((a, b) => (a.name.toUpperCase() < b.name.toUpperCase() ? -1 : 1))
        return jsonResponse(201, created)
      },
    },
  }
}

const valueInput = (name: string) => screen.getByLabelText(`Value for ${name}`)
const remarksInput = (name: string) => screen.getByLabelText(`Remarks for ${name}`)
const save = () => screen.getByRole('button', { name: 'Save' })
const discard = () => screen.getByRole('button', { name: 'Discard' })

async function replace(user: ReturnType<typeof userEvent.setup>, input: HTMLElement, text: string) {
  await user.clear(input)
  if (text) await user.type(input, text)
}

async function openPage() {
  renderApp('/system-config')
  await screen.findByRole('table', { name: 'System settings' })
}

describe('SystemConfigPage', () => {
  it('shows the four columns and one row per setting, with the guard-rail note', async () => {
    mockApi(settingsServer().routes)

    await openPage()

    expect(screen.getByRole('heading', { name: 'System Config' })).toBeInTheDocument()
    expect(screen.getByText('Changes to built-in settings apply immediately. Added settings are stored for future use.')).toBeInTheDocument()
    const table = screen.getByRole('table', { name: 'System settings' })
    const headers = within(table).getAllByRole('columnheader').map((h) => h.textContent)
    expect(headers).toEqual(['Name', 'Value', 'Remarks', 'Modified On'])

    const rows = within(table).getAllByRole('row').slice(1)
    expect(rows).toHaveLength(3)
    expect(within(rows[0]).getByRole('rowheader')).toHaveTextContent('audit_page_size')
    expect(within(rows[0]).getByLabelText('Value for audit_page_size')).toHaveValue('20')
    expect(within(rows[0]).getByLabelText('Remarks for audit_page_size')).toHaveValue('Entries per page.')
    expect(within(rows[0]).getByText(formatLocalDateTime('2026-12-04T07:45:00Z'))).toBeInTheDocument()
    expect(within(rows[2]).getByLabelText('Remarks for scheduler_members_per_day')).toHaveValue('')
  })

  it('formats Modified On with the date and the time', async () => {
    mockApi(settingsServer().routes)

    await openPage()

    const shown = formatLocalDateTime('2026-12-04T07:45:00Z')
    expect(shown).toMatch(/2026/)
    expect(shown).toMatch(/\d:\d\d/)
    expect(screen.getByText(shown).closest('time')).toHaveAttribute('datetime', '2026-12-04T07:45:00Z')
  })

  it('shows the name as plain text, not as an editable field', async () => {
    mockApi(settingsServer().routes)

    await openPage()

    expect(screen.queryByRole('textbox', { name: /^Name/ })).not.toBeInTheDocument()
    for (const input of screen.getAllByRole('textbox')) expect(input).not.toHaveValue('audit_page_size')
    expect(screen.getAllByRole('textbox')).toHaveLength(6) // a value and a remarks input on each of the three rows
  })

  it('has no delete controls', async () => {
    mockApi(settingsServer().routes)

    await openPage()

    expect(screen.queryByRole('button', { name: /delete|remove/i })).not.toBeInTheDocument()
  })

  it('disables Save and Discard until something changes', async () => {
    const user = userEvent.setup()
    mockApi(settingsServer().routes)
    await openPage()

    expect(save()).toBeDisabled()
    expect(discard()).toBeDisabled()

    await user.type(valueInput('scheduler_members_per_day'), '1')

    expect(save()).toBeEnabled()
    expect(discard()).toBeEnabled()
  })

  it('sends one PUT with only the changed rows when Save is clicked', async () => {
    const user = userEvent.setup()
    const server = settingsServer()
    const api = mockApi(server.routes)
    await openPage()

    await replace(user, valueInput('audit_page_size'), '30')
    await replace(user, remarksInput('scheduler_members_per_day'), '  Recent movements  ')
    await user.click(save())

    expect(await screen.findByText('Saved 2 settings.')).toBeInTheDocument()
    expect(await screen.findByText('Saved 2 settings.')).toBeInTheDocument()
    expect(api.callsTo(SAVE)).toHaveLength(1)
    expect(api.callsTo(SAVE)[0].body).toEqual({
      items: [
        { id: 's1', value: '30', remarks: 'Entries per page.' },
        { id: 's3', value: '200', remarks: 'Recent movements' },
      ],
    })
    // The page now shows what the server returned, so nothing is marked modified and Save is idle again.
    await waitFor(() => expect(save()).toBeDisabled())
    expect(screen.queryByText('Modified')).not.toBeInTheDocument()
    expect(valueInput('audit_page_size')).toHaveValue('30')
    expect(remarksInput('scheduler_members_per_day')).toHaveValue('Recent movements')
    // Both saved rows show the new timestamp; the untouched one keeps its own.
    expect(screen.getAllByText(formatLocalDateTime('2026-12-07T10:00:00Z'), { selector: 'time' })).toHaveLength(2)
    expect(screen.getByText(formatLocalDateTime('2026-12-05T01:00:00Z'), { selector: 'time' })).toBeInTheDocument()
  })

  it('says "Saved 1 setting." for a single row', async () => {
    const user = userEvent.setup()
    mockApi(settingsServer().routes)
    await openPage()

    await user.type(valueInput('scheduler_members_per_day'), '0')
    await user.click(save())

    expect(await screen.findByText('Saved 1 setting.')).toBeInTheDocument()
  })

  it('makes an open calendar load again after a save, since a setting can change what it shows', async () => {
    const user = userEvent.setup()
    const teams = vi.fn(() => [])
    mockApi({
      ...settingsServer().routes,
      'GET /api/calendar/teams': teams,
    })
    renderApp('/scheduler')
    await screen.findByText(/There are no teams yet/)
    await user.click(screen.getByRole('button', { name: 'Administration' }))
    await user.click(screen.getByRole('link', { name: 'System Config' }))
    await screen.findByRole('table', { name: 'System settings' })
    await replace(user, valueInput('scheduler_members_per_day'), '3')
    await user.click(save())
    expect(await screen.findByText('Saved 1 setting.')).toBeInTheDocument()

    await user.click(screen.getByRole('link', { name: 'Scheduler' }))

    await waitFor(() => expect(teams).toHaveBeenCalledTimes(2))
  })

  it('saves when Enter is pressed in any input', async () => {
    const user = userEvent.setup()
    const api = mockApi(settingsServer().routes)
    await openPage()

    await replace(user, valueInput('scheduler_fairness_months'), '12')
    await user.type(remarksInput('audit_page_size'), '!{Enter}')

    expect(await screen.findByText('Saved 2 settings.')).toBeInTheDocument()
    expect(api.callsTo(SAVE)).toHaveLength(1)
    expect(api.callsTo(SAVE)[0].body).toEqual({
      items: [
        { id: 's1', value: '20', remarks: 'Entries per page.!' },
        { id: 's2', value: '12', remarks: 'Months looked back.' },
      ],
    })
  })

  it('does not send anything when Enter is pressed and nothing changed', async () => {
    const user = userEvent.setup()
    const api = mockApi(settingsServer().routes)
    await openPage()

    await user.click(valueInput('scheduler_members_per_day'))
    await user.keyboard('{Enter}')

    expect(api.callsTo(SAVE)).toHaveLength(0)
  })

  it('treats a change that trims back to the saved text as no change', async () => {
    const user = userEvent.setup()
    mockApi(settingsServer().routes)
    await openPage()

    await user.type(valueInput('scheduler_members_per_day'), '  ')

    expect(save()).toBeDisabled()
    expect(screen.queryByText('Modified')).not.toBeInTheDocument()
  })

  it('Discard puts every edit back', async () => {
    const user = userEvent.setup()
    const api = mockApi(settingsServer().routes)
    await openPage()
    await replace(user, valueInput('audit_page_size'), '99')
    await replace(user, remarksInput('scheduler_fairness_months'), 'changed')

    await user.click(discard())

    expect(valueInput('audit_page_size')).toHaveValue('20')
    expect(remarksInput('scheduler_fairness_months')).toHaveValue('Months looked back.')
    expect(save()).toBeDisabled()
    expect(discard()).toBeDisabled()
    expect(screen.queryByText('Modified')).not.toBeInTheDocument()
    expect(api.callsTo(SAVE)).toHaveLength(0)
  })

  it('marks edited rows with a Modified cue (text, not only colour) and only those rows', async () => {
    const user = userEvent.setup()
    mockApi(settingsServer().routes)
    await openPage()

    await replace(user, valueInput('scheduler_fairness_months'), '11')

    const badges = screen.getAllByText('Modified')
    expect(badges).toHaveLength(1)
    expect(badges[0]).toHaveClass('settings-badge')
    expect(badges[0]).not.toHaveClass('badge--rx')
    const row = badges[0].closest('tr')!
    expect(within(row).getByRole('rowheader')).toHaveTextContent('scheduler_fairness_months')
    expect(row).toHaveClass('settings-row--modified')
    const untouched = within(screen.getByRole('table')).getAllByRole('row').filter((r) => r !== row && r.classList.contains('settings-row'))
    for (const other of untouched) expect(other).not.toHaveClass('settings-row--modified')

    await replace(user, valueInput('scheduler_fairness_months'), '10')
    expect(screen.queryByText('Modified')).not.toBeInTheDocument()
  })

  it('disables the buttons and sends a single request while a save is in flight', async () => {
    const user = userEvent.setup()
    const api = mockApi(settingsServer().routes)
    const original = vi.mocked(fetch).getMockImplementation()!
    let release: () => void = () => {}
    vi.mocked(fetch).mockImplementation(async (input, init) => {
      if (init?.method === 'PUT') await new Promise<void>((resolve) => (release = resolve))
      return original(input, init)
    })
    await openPage()
    await replace(user, valueInput('scheduler_members_per_day'), '300')

    await user.click(save())
    await waitFor(() => expect(save()).toBeDisabled())
    expect(discard()).toBeDisabled()
    await user.type(valueInput('scheduler_members_per_day'), '9') // read-only while saving
    await user.keyboard('{Enter}')
    expect(valueInput('scheduler_members_per_day')).toHaveValue('300')

    release()
    expect(await screen.findByText('Saved 1 setting.')).toBeInTheDocument()
    expect(api.callsTo(SAVE)).toHaveLength(1)
  })

  describe('server errors', () => {
    it('shows row errors under the right input, using the index of the rows that were sent', async () => {
      const user = userEvent.setup()
      const server = settingsServer()
      mockApi({
        ...server.routes,
        // Rows s1 and s3 were sent, so items[1] is the third row on screen (s3), not the second.
        [SAVE]: () =>
          jsonResponse(400, {
            title: 'Invalid',
            errors: { 'items[1].value': ['Enter a whole number from 1 to 1,000.'], 'items[0].remarks': ['Remarks must be 500 characters or fewer.'] },
          }),
      })
      await openPage()
      await replace(user, valueInput('audit_page_size'), '30')
      await replace(user, valueInput('scheduler_members_per_day'), '5000')

      await user.click(save())

      const bad = valueInput('scheduler_members_per_day')
      await waitFor(() => expect(bad).toBeInvalid())
      expect(bad).toHaveAccessibleDescription('Enter a whole number from 1 to 1,000.')
      expect(remarksInput('audit_page_size')).toBeInvalid()
      expect(remarksInput('audit_page_size')).toHaveAccessibleDescription('Remarks must be 500 characters or fewer.')
      expect(valueInput('audit_page_size')).not.toBeInvalid()
      expect(valueInput('scheduler_fairness_months')).not.toBeInvalid()
      expect(remarksInput('scheduler_members_per_day')).not.toBeInvalid()
      expect(screen.queryByRole('alert')).not.toBeInTheDocument()
      // The person's edits are kept so they can fix them and save again.
      expect(bad).toHaveValue('5000')
      expect(valueInput('audit_page_size')).toHaveValue('30')
      expect(save()).toBeEnabled()
    })

    it('clears the form-level alert as soon as the PM edits something', async () => {
      const user = userEvent.setup()
      mockApi({ ...settingsServer().routes, [SAVE]: () => jsonResponse(500, { title: 'Boom' }) })
      await openPage()
      await replace(user, valueInput('scheduler_members_per_day'), '300')
      await user.click(save())
      expect(await screen.findByRole('alert')).toBeInTheDocument()

      await user.type(valueInput('scheduler_members_per_day'), '1')

      expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    })

    it('clears a row error when that row is edited, and a retry sends the fixed row', async () => {
      const user = userEvent.setup()
      let attempts = 0
      const server = settingsServer()
      const api = mockApi({
        ...server.routes,
        [SAVE]: (request: MockRequest) =>
          ++attempts === 1
            ? jsonResponse(400, { errors: { 'items[0].value': ['Enter a whole number from 1 to 1,000.'] } })
            : server.routes[SAVE](request),
      })
      await openPage()
      await replace(user, valueInput('scheduler_members_per_day'), '5000')
      await user.click(save())
      await waitFor(() => expect(valueInput('scheduler_members_per_day')).toBeInvalid())

      await replace(user, valueInput('scheduler_members_per_day'), '500')
      expect(valueInput('scheduler_members_per_day')).not.toBeInvalid()
      await user.click(save())

      expect(await screen.findByText('Saved 1 setting.')).toBeInTheDocument()
      expect(api.callsTo(SAVE)).toHaveLength(2)
      expect(api.callsTo(SAVE)[1].body).toEqual({ items: [{ id: 's3', value: '500', remarks: null }] })
    })

    it.each([
      ['an unmapped 400', () => jsonResponse(400, { title: 'Invalid', errors: { request: ['The request is not valid.'] } }), 'The request is not valid.'],
      ['a 400 with an unknown row id', () => jsonResponse(400, { errors: { 'items[0].id': ['Setting not found.'] } }), 'Setting not found.'],
      ['a 400 with no errors', () => jsonResponse(400, { title: 'One or more validation errors occurred.', errors: {} }), 'Could not save the settings. Please try again.'],
      ['a server error', () => jsonResponse(500, { title: 'Boom' }), 'Could not save the settings. Please try again.'],
      [
        'a network failure',
        () => {
          throw new TypeError('Failed to fetch')
        },
        'Could not save the settings. Please try again.',
      ],
    ])('shows a form-level alert for %s and keeps the edits', async (_name, respond, message) => {
      const user = userEvent.setup()
      mockApi({ ...settingsServer().routes, [SAVE]: respond })
      await openPage()
      await replace(user, valueInput('scheduler_members_per_day'), '300')

      await user.click(save())

      expect(await screen.findByRole('alert')).toHaveTextContent(message)
      expect(valueInput('scheduler_members_per_day')).toHaveValue('300')
      expect(screen.queryByText(/^Saved/)).not.toBeInTheDocument()
      expect(save()).toBeEnabled()
    })

    it('checks the value and lengths before sending anything', async () => {
      const user = userEvent.setup()
      const api = mockApi(settingsServer().routes)
      await openPage()
      await replace(user, valueInput('scheduler_members_per_day'), '   ')
      await user.click(remarksInput('audit_page_size'))
      await user.paste('x'.repeat(501))
      await user.click(valueInput('scheduler_fairness_months'))
      await user.paste('v'.repeat(501))

      await user.click(save())

      expect(valueInput('scheduler_members_per_day')).toHaveAccessibleDescription('Value is required.')
      expect(valueInput('scheduler_members_per_day')).toBeInvalid()
      expect(remarksInput('audit_page_size')).toHaveAccessibleDescription('Remarks must be 500 characters or fewer.')
      expect(valueInput('scheduler_fairness_months')).toHaveAccessibleDescription('Value must be 500 characters or fewer.')
      expect(api.callsTo(SAVE)).toHaveLength(0)
    })

    it('shows an alert when the list cannot be loaded', async () => {
      mockApi({ ...signedIn('SuperAdmin'), [SETTINGS]: () => jsonResponse(500, { title: 'Boom' }) })

      renderApp('/system-config')

      expect(await screen.findByRole('alert')).toHaveTextContent('Could not load settings.')
      expect(screen.queryByRole('table')).not.toBeInTheDocument()
    })
  })

  describe('Add setting dialog', () => {
    const openDialog = async (user: ReturnType<typeof userEvent.setup>) => {
      await user.click(screen.getByRole('button', { name: 'Add setting' }))
      return screen.findByRole('dialog', { name: 'Add setting' })
    }

    it('opens an accessible modal dialog with focus on the first field', async () => {
      const user = userEvent.setup()
      mockApi(settingsServer().routes)
      await openPage()

      const dialog = await openDialog(user)

      expect(dialog).toHaveAttribute('aria-modal', 'true')
      expect(within(dialog).getByRole('heading', { name: 'Add setting' })).toBeInTheDocument()
      expect(within(dialog).getByLabelText('Name')).toHaveFocus()
      expect(dialog).toContainElement(document.activeElement as HTMLElement)
      expect(within(dialog).getByLabelText('Name')).toHaveAccessibleDescription('Lowercase letters, digits and underscores, e.g. audit_page_size.')
      expect(within(dialog).getByLabelText('Value')).toBeInTheDocument()
      expect(within(dialog).getByLabelText('Remarks')).toBeInTheDocument()
      expect(within(dialog).getByRole('button', { name: 'Add' })).toBeInTheDocument()
      expect(within(dialog).getByRole('button', { name: 'Cancel' })).toBeInTheDocument()
    })

    it('stops the page behind from scrolling while open and restores it on close', async () => {
      const user = userEvent.setup()
      mockApi(settingsServer().routes)
      await openPage()
      document.body.style.overflow = 'auto'

      await openDialog(user)
      expect(document.body.style.overflow).toBe('hidden')
      await user.keyboard('{Escape}')

      expect(document.body.style.overflow).toBe('auto')
      document.body.style.overflow = ''
    })

    it('restores body scrolling when the page is left while the dialog is open', async () => {
      const user = userEvent.setup()
      mockApi(settingsServer().routes)
      const view = renderApp('/system-config')
      await screen.findByRole('table', { name: 'System settings' })
      await openDialog(user)
      expect(document.body.style.overflow).toBe('hidden')

      view.unmount()

      expect(document.body.style.overflow).toBe('')
    })

    it('closes on Escape and returns focus to the Add setting button', async () => {
      const user = userEvent.setup()
      mockApi(settingsServer().routes)
      await openPage()
      await openDialog(user)

      await user.keyboard('{Escape}')

      expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
      expect(screen.getByRole('button', { name: 'Add setting' })).toHaveFocus()
    })

    it('closes with Cancel and on a backdrop click, returning focus each time', async () => {
      const user = userEvent.setup()
      mockApi(settingsServer().routes)
      await openPage()

      const dialog = await openDialog(user)
      await user.click(within(dialog).getByRole('button', { name: 'Cancel' }))
      expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
      expect(screen.getByRole('button', { name: 'Add setting' })).toHaveFocus()

      const again = await openDialog(user)
      await user.click(again.parentElement!)
      expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
      expect(screen.getByRole('button', { name: 'Add setting' })).toHaveFocus()
    })

    it('keeps Tab and Shift+Tab inside the dialog', async () => {
      const user = userEvent.setup()
      mockApi(settingsServer().routes)
      await openPage()
      const dialog = await openDialog(user)
      const name = within(dialog).getByLabelText('Name')
      const add = within(dialog).getByRole('button', { name: 'Add' })

      await user.tab({ shift: true })
      expect(add).toHaveFocus()
      await user.tab()
      expect(name).toHaveFocus()
    })

    it('checks the fields before sending', async () => {
      const user = userEvent.setup()
      const api = mockApi(settingsServer().routes)
      await openPage()
      const dialog = await openDialog(user)

      await user.click(within(dialog).getByRole('button', { name: 'Add' }))

      const name = within(dialog).getByLabelText('Name')
      const value = within(dialog).getByLabelText('Value')
      expect(name).toBeInvalid()
      expect(name).toHaveAccessibleDescription(expect.stringContaining('Name is required.'))
      expect(name).toHaveAccessibleDescription(expect.stringContaining('Lowercase letters, digits and underscores, e.g. audit_page_size.'))
      expect(value).toBeInvalid()
      expect(value).toHaveAccessibleDescription('Value is required.')
      expect(api.callsTo(ADD)).toHaveLength(0)

      await user.type(name, 'bad name!')
      await user.type(value, 'x')
      await user.click(within(dialog).getByRole('button', { name: 'Add' }))
      expect(name).toHaveAccessibleDescription(expect.stringContaining('Use lowercase letters, digits and underscores, starting with a letter'))
      expect(value).not.toBeInvalid()
      expect(api.callsTo(ADD)).toHaveLength(0)
    })

    it('shows a server error on the name field and keeps the dialog open', async () => {
      const user = userEvent.setup()
      mockApi({
        ...settingsServer().routes,
        [ADD]: () => jsonResponse(400, { title: 'Invalid', errors: { name: ['A setting with this name already exists.'] } }),
      })
      await openPage()
      const dialog = await openDialog(user)
      await user.type(within(dialog).getByLabelText('Name'), 'scheduler_members_per_day')
      await user.type(within(dialog).getByLabelText('Value'), '5')

      await user.click(within(dialog).getByRole('button', { name: 'Add' }))

      const name = within(dialog).getByLabelText('Name')
      await waitFor(() => expect(name).toBeInvalid())
      expect(name).toHaveAccessibleDescription(expect.stringContaining('A setting with this name already exists.'))
      expect(within(dialog).queryByRole('alert')).not.toBeInTheDocument()
      expect(screen.getByRole('dialog')).toBeInTheDocument()
      expect(name).toHaveValue('scheduler_members_per_day')
    })

    it('shows value and remarks server errors under their own fields', async () => {
      const user = userEvent.setup()
      mockApi({
        ...settingsServer().routes,
        [ADD]: () => jsonResponse(400, { errors: { value: ['Value is required.'], remarks: ['Remarks must be 500 characters or fewer.'] } }),
      })
      await openPage()
      const dialog = await openDialog(user)
      await user.type(within(dialog).getByLabelText('Name'), 'my_setting')
      await user.type(within(dialog).getByLabelText('Value'), 'x')

      await user.click(within(dialog).getByRole('button', { name: 'Add' }))

      await waitFor(() => expect(within(dialog).getByLabelText('Value')).toBeInvalid())
      expect(within(dialog).getByLabelText('Remarks')).toHaveAccessibleDescription(expect.stringContaining('Remarks must be 500 characters or fewer.'))
      expect(within(dialog).getByLabelText('Name')).not.toBeInvalid()
    })

    it.each([
      ['an unmapped 400', () => jsonResponse(400, { errors: { request: ['The request is not valid.'] } }), 'The request is not valid.'],
      ['a server error', () => jsonResponse(500, { title: 'Boom' }), 'Could not add the setting.'],
      [
        'a network failure',
        () => {
          throw new TypeError('Failed to fetch')
        },
        'Could not add the setting.',
      ],
    ])('shows an alert inside the dialog for %s', async (_name, respond, message) => {
      const user = userEvent.setup()
      mockApi({ ...settingsServer().routes, [ADD]: respond })
      await openPage()
      const dialog = await openDialog(user)
      await user.type(within(dialog).getByLabelText('Name'), 'my_setting')
      await user.type(within(dialog).getByLabelText('Value'), 'x')

      await user.click(within(dialog).getByRole('button', { name: 'Add' }))

      expect(await within(dialog).findByRole('alert')).toHaveTextContent(message)
      expect(screen.getByRole('dialog')).toBeInTheDocument()
    })

    it('adds the setting, closes, shows the new row in sorted position and says so', async () => {
      const user = userEvent.setup()
      const api = mockApi(settingsServer().routes)
      await openPage()
      const dialog = await openDialog(user)

      await user.type(within(dialog).getByLabelText('Name'), '  Calendar_Banner  ')
      await user.type(within(dialog).getByLabelText('Value'), ' hello ')
      await user.click(within(dialog).getByRole('button', { name: 'Add' }))

      expect(await screen.findByText('Setting added.')).toBeInTheDocument()
      expect(await screen.findByText('Setting added.')).toBeInTheDocument()
      expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
      expect(screen.getByRole('button', { name: 'Add setting' })).toHaveFocus()
      expect(api.callsTo(ADD)).toHaveLength(1)
      expect(api.callsTo(ADD)[0].body).toEqual({ name: 'Calendar_Banner', value: 'hello', remarks: null })
      const names = within(screen.getByRole('table')).getAllByRole('rowheader').map((h) => h.textContent)
      expect(names).toEqual(['audit_page_size', 'calendar_banner', 'scheduler_fairness_months', 'scheduler_members_per_day'])
      expect(valueInput('calendar_banner')).toHaveValue('hello')
    })

    it('checks the name case-insensitively but sends it as typed, and shows the stored lowercase name', async () => {
      const user = userEvent.setup()
      const api = mockApi(settingsServer().routes)
      await openPage()
      const dialog = await openDialog(user)

      await user.type(within(dialog).getByLabelText('Name'), 'Shop_Foo')
      await user.type(within(dialog).getByLabelText('Value'), '1')
      await user.click(within(dialog).getByRole('button', { name: 'Add' }))

      expect(await screen.findByText('Setting added.')).toBeInTheDocument()
      expect(api.callsTo(ADD)[0].body).toEqual({ name: 'Shop_Foo', value: '1', remarks: null })
      expect(valueInput('shop_foo')).toHaveValue('1')
    })

    it.each(['audit.page_size', 'audit-page-size', '9lives', '_leading', 'has space'])('rejects the name "%s" before sending', async (typed) => {
      const user = userEvent.setup()
      const api = mockApi(settingsServer().routes)
      await openPage()
      const dialog = await openDialog(user)

      await user.type(within(dialog).getByLabelText('Name'), typed)
      await user.type(within(dialog).getByLabelText('Value'), '1')
      await user.click(within(dialog).getByRole('button', { name: 'Add' }))

      expect(within(dialog).getByLabelText('Name')).toHaveAccessibleDescription(
        expect.stringContaining('Use lowercase letters, digits and underscores, starting with a letter (e.g. audit_page_size).'),
      )
      expect(api.callsTo(ADD)).toHaveLength(0)
    })

    it('keeps unsaved edits in the table when a setting is added', async () => {
      const user = userEvent.setup()
      mockApi(settingsServer().routes)
      await openPage()
      await replace(user, valueInput('scheduler_members_per_day'), '300')
      const dialog = await openDialog(user)
      await user.type(within(dialog).getByLabelText('Name'), 'my_setting')
      await user.type(within(dialog).getByLabelText('Value'), '1')

      await user.click(within(dialog).getByRole('button', { name: 'Add' }))

      await screen.findByText('Setting added.')
      expect(valueInput('scheduler_members_per_day')).toHaveValue('300')
      expect(save()).toBeEnabled()
    })

    it('submits only the dialog when Enter is pressed in it', async () => {
      const user = userEvent.setup()
      const api = mockApi(settingsServer().routes)
      await openPage()
      await replace(user, valueInput('scheduler_members_per_day'), '300') // a pending edit that must not be saved by the dialog's Enter
      const dialog = await openDialog(user)
      await user.type(within(dialog).getByLabelText('Name'), 'my_setting')
      await user.type(within(dialog).getByLabelText('Value'), '1{Enter}')

      expect(await screen.findByText('Setting added.')).toBeInTheDocument()
      expect(api.callsTo(ADD)).toHaveLength(1)
      expect(api.callsTo(SAVE)).toHaveLength(0)
    })

    it('does not use the table form for the dialog (no nested forms)', async () => {
      const user = userEvent.setup()
      mockApi(settingsServer().routes)
      await openPage()

      const dialog = await openDialog(user)

      expect(dialog.closest('form')).toBeNull()
      expect(screen.getByRole('table').closest('form')).not.toContainElement(dialog)
    })
  })

  describe('access', () => {
    it.each(['PM', 'Lead', 'Member'] as const)('denies %s the page', async (role) => {
      const api = mockApi({ ...signedIn(role), [SETTINGS]: () => systemSettings() })

      renderApp('/system-config')

      expect(await screen.findByRole('heading', { name: 'Access denied' })).toBeInTheDocument()
      expect(api.callsTo(SETTINGS)).toHaveLength(0)
    })

    it('puts a System Config link after Users in the superadmin navigation', async () => {
      mockApi({ ...settingsServer().routes })

      renderApp('/system-config')

      const nav = await screen.findByRole('navigation', { name: 'Main' })
      const links = within(nav).getAllByRole('link').map((link) => link.textContent)
      expect(links.indexOf('System Config')).toBe(links.indexOf('Users') + 1)
      expect(within(nav).getByRole('link', { name: 'System Config' })).toHaveAttribute('href', '/system-config')
    })
  })
})
