import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { signedIn } from '@/shared/test/auth'
import { systemSetting } from '@/shared/test/fixtures'
import { mockApi } from '@/shared/test/mockApi'
import { renderApp } from '@/shared/test/render'

const SAVE = 'PUT /api/admin/settings'
const rows = () => [
  systemSetting({ id: 's1', name: 'alpha_days', value: '90', remarks: 'Expiry window' }),
  systemSetting({ id: 's2', name: 'beta_days', value: '7', remarks: null }),
  systemSetting({ id: 's3', name: 'beta_size', value: '90', remarks: 'Rows on a PAGE' }),
]

const names = () =>
  within(screen.getByRole('table', { name: 'System settings' }))
    .getAllByRole('rowheader')
    .map((cell) => cell.querySelector('.settings-name')?.textContent)

async function openPage() {
  const api = mockApi({
    ...signedIn('SuperAdmin'),
    'GET /api/admin/settings': rows,
    'POST /api/admin/settings': () => systemSetting({ id: 's4', name: 'gamma', value: '1', remarks: null }),
    [SAVE]: rows,
  })
  renderApp('/system-config')
  await screen.findByRole('table', { name: 'System settings' })
  return { api, bar: within(screen.getByRole('search', { name: 'Filter settings' })) }
}

describe('SystemConfigPage filters', () => {
  it('narrows by name, value and remarks together, ignoring case', async () => {
    const user = userEvent.setup()
    const { bar } = await openPage()

    await user.type(bar.getByLabelText('Name'), 'BETA')
    expect(names()).toEqual(['beta_days', 'beta_size'])
    await user.type(bar.getByLabelText('Value'), '90')
    expect(names()).toEqual(['beta_size'])
    await user.type(bar.getByLabelText('Remarks'), 'page')
    expect(names()).toEqual(['beta_size'])

    await user.type(bar.getByLabelText('Remarks'), ' two')
    expect(screen.getByText('No settings match.')).toBeInTheDocument()
  })

  it('keeps a row being edited in view, so nothing unsaved is hidden', async () => {
    const user = userEvent.setup()
    const { bar } = await openPage()
    const value = screen.getByLabelText('Value for alpha_days')
    await user.clear(value)
    await user.type(value, '30')

    await user.type(bar.getByLabelText('Name'), 'beta_size')
    expect(names()).toEqual(['alpha_days', 'beta_size'])

    await user.click(screen.getByRole('button', { name: 'Discard' }))
    expect(names()).toEqual(['beta_size'])
  })

  it('lets go of a row that is put back to its saved text, once it is left', async () => {
    const user = userEvent.setup()
    const { bar } = await openPage()
    await user.type(bar.getByLabelText('Name'), 'alpha')
    const value = screen.getByLabelText('Value for alpha_days')
    await user.type(value, '{Backspace}')
    await user.clear(bar.getByLabelText('Name'))
    await user.type(bar.getByLabelText('Name'), 'beta_size')
    expect(names()).toEqual(['alpha_days', 'beta_size'])

    await user.type(value, '0')
    // Still being typed in: it stays under the cursor.
    expect(names()).toEqual(['alpha_days', 'beta_size'])
    expect(value).toHaveFocus()
    await user.click(bar.getByLabelText('Name'))

    expect(names()).toEqual(['beta_size'])
  })

  it('clears the filters when a setting is added, so the new row is in view', async () => {
    const user = userEvent.setup()
    const { bar } = await openPage()
    await user.type(bar.getByLabelText('Name'), 'alpha')
    await user.click(screen.getByRole('button', { name: 'Add setting' }))
    const dialog = within(screen.getByRole('dialog'))
    await user.type(dialog.getByLabelText('Name'), 'gamma')
    await user.type(dialog.getByLabelText('Value'), '1')

    await user.click(dialog.getByRole('button', { name: 'Add' }))

    await waitFor(() => expect(names()).toEqual(['alpha_days', 'beta_days', 'beta_size', 'gamma']))
    expect(bar.getByLabelText('Name')).toHaveValue('')
  })

  it('does not save when Enter is pressed in a filter', async () => {
    const user = userEvent.setup()
    const { api, bar } = await openPage()
    await user.type(screen.getByLabelText('Remarks for beta_days'), 'x')

    await user.type(bar.getByLabelText('Name'), 'beta{Enter}')

    await waitFor(() => expect(names()).toEqual(['beta_days', 'beta_size']))
    expect(api.callsTo(SAVE)).toHaveLength(0)
  })
})

describe('SystemConfigPage sorting', () => {
  it('sorts by the saved values, numbers as numbers, and does not move a row being edited', async () => {
    const user = userEvent.setup()
    await openPage()

    await user.click(screen.getByRole('button', { name: 'Value' }))
    expect(names()).toEqual(['beta_days', 'alpha_days', 'beta_size'])

    const value = screen.getByLabelText('Value for beta_days')
    await user.clear(value)
    await user.type(value, '500')
    expect(names()).toEqual(['beta_days', 'alpha_days', 'beta_size'])
    expect(value).toHaveFocus()

    await user.click(screen.getByRole('button', { name: 'Remarks' }))
    expect(names()).toEqual(['alpha_days', 'beta_size', 'beta_days'])
  })
})
