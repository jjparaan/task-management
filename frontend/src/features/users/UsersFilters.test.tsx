import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import type { User } from './types'
import { signedIn } from '@/shared/test/auth'
import { mockApi } from '@/shared/test/mockApi'
import { renderApp } from '@/shared/test/render'

const account = (id: string, username: string, fullName: string, role: string): User => ({
  id, username, fullName, roles: [role], isActive: true, canManage: true, isLocked: false, canUnlock: false,
})

const names = () =>
  within(screen.getByRole('table', { name: 'Users' })).getAllByRole('rowheader').map((cell) => cell.textContent)

async function openPage() {
  mockApi({
    ...signedIn('PM'),
    'GET /api/admin/users': () => [
      account('u1', 'ana', 'Zed Reyes', 'Lead'),
      account('u2', 'ben', 'Ana Cruz', 'Member'),
      account('u3', 'cora', 'Ana Reyes', 'Lead'),
    ],
  })
  renderApp('/users')
  await screen.findByRole('table', { name: 'Users' })
  return within(screen.getByRole('search', { name: 'Filter users' }))
}

describe('UsersPage filters', () => {
  it('narrows by name, username and role together, ignoring case', async () => {
    const user = userEvent.setup()
    const bar = await openPage()
    expect(names()).toEqual(['Zed Reyes', 'Ana Cruz', 'Ana Reyes'])

    await user.type(bar.getByLabelText('Name'), ' ANA')
    expect(names()).toEqual(['Ana Cruz', 'Ana Reyes'])

    await user.selectOptions(bar.getByLabelText('Role'), 'Lead')
    expect(names()).toEqual(['Ana Reyes'])

    await user.clear(bar.getByLabelText('Name'))
    await user.type(bar.getByLabelText('Username'), 'AN')
    expect(names()).toEqual(['Zed Reyes'])
  })

  it('offers the roles in use, and says when nobody matches', async () => {
    const user = userEvent.setup()
    const bar = await openPage()
    expect(within(bar.getByLabelText('Role')).getAllByRole('option').map((o) => o.textContent)).toEqual(['All roles', 'Lead', 'Member'])

    await user.type(bar.getByLabelText('Username'), 'nobody')

    expect(screen.getByText('No users match.')).toBeInTheDocument()
    expect(screen.queryByRole('table', { name: 'Users' })).not.toBeInTheDocument()
  })
})

describe('UsersPage sorting', () => {
  it('starts by username and sorts by the clicked column within the filter', async () => {
    const user = userEvent.setup()
    const bar = await openPage()
    const sortBy = (name: string) => user.click(screen.getByRole('button', { name }))
    expect(screen.getByRole('columnheader', { name: 'Username' })).toHaveAttribute('aria-sort', 'ascending')

    await sortBy('Name')
    expect(names()).toEqual(['Ana Cruz', 'Ana Reyes', 'Zed Reyes'])
    await sortBy('Role')
    await sortBy('Role')
    expect(names()).toEqual(['Ana Cruz', 'Zed Reyes', 'Ana Reyes'])

    await user.type(bar.getByLabelText('Name'), 'reyes')
    await sortBy('Username')
    await sortBy('Username')
    expect(names()).toEqual(['Ana Reyes', 'Zed Reyes'])
  })
})
