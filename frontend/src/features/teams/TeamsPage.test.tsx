import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import type { Team, TeamsData } from './types'
import { signedIn } from '@/shared/test/auth'
import { jsonResponse, mockApi } from '@/shared/test/mockApi'
import type { MockRequest } from '@/shared/test/mockApi'
import { renderApp } from '@/shared/test/render'

const ana = { id: 'a', name: 'Ana Cruz', isActive: true }
const ben = { id: 'b', name: 'Ben Diaz', isActive: true }
const old = { id: 'o', name: 'Olga Old', isActive: false }
const alpha: Team = { id: 't1', name: 'Alpha', isArchived: false, leads: [ana], members: [ben, old] }
const beta: Team = { id: 't2', name: 'Beta', isArchived: false, leads: [], members: [] }
const gone: Team = { id: 't3', name: 'Gone', isArchived: true, leads: [], members: [] }
const data: TeamsData = {
  teams: [alpha, beta, gone],
  people: [
    { id: 'a', name: 'Ana Cruz', username: 'ana', teamId: null, teamName: null },
    { id: 'b', name: 'Ben Diaz', username: 'ben', teamId: 't1', teamName: 'Alpha' },
    { id: 'c', name: 'Cara Lim', username: 'cara', teamId: null, teamName: null },
  ],
}

function serve(routes: Parameters<typeof mockApi>[0] = {}) {
  return mockApi({ ...signedIn('PM'), 'GET /api/admin/teams': () => data, ...routes })
}
const rows = () => within(screen.getByRole('table', { name: 'Teams' })).getAllByRole('row').slice(1)
const chosen = (dialog: HTMLElement, who: 'leads' | 'members') => within(dialog).getByRole('region', { name: `Chosen ${who}` })
const tick = (dialog: HTMLElement, name: string) => within(dialog).getByRole('checkbox', { name })

describe('TeamsPage', () => {
  it('lists teams with their leads, members and status, and filters them', async () => {
    const user = userEvent.setup()
    serve()
    renderApp('/teams')
    await screen.findByRole('table', { name: 'Teams' })

    expect(rows().map((row) => row.querySelector('th')!.textContent)).toEqual(['Alpha', 'Beta', 'Gone'])
    expect(rows()[0]).toHaveTextContent('Ana Cruz')
    expect(rows()[0]).toHaveTextContent('2: Ben Diaz, Olga Old')
    expect(rows()[2]).toHaveTextContent('Archived')

    await user.selectOptions(screen.getByRole('combobox', { name: 'Status' }), 'Active')
    expect(rows()).toHaveLength(2)
    await user.type(screen.getByLabelText('Lead or member'), 'ben')
    expect(rows()).toHaveLength(1)
  })

  it('adds a team, and says where a member would move from', async () => {
    const user = userEvent.setup()
    const api = serve({ 'POST /api/admin/teams': () => ({ ...beta, name: 'New' }) })
    renderApp('/teams')
    await screen.findByRole('table', { name: 'Teams' })
    await user.click(screen.getByRole('button', { name: 'Add team' }))
    const dialog = await screen.findByRole('dialog', { name: 'Add a team' })

    await user.type(within(dialog).getByLabelText('Name'), ' New ')
    await user.click(tick(dialog, 'Ana Cruz, lead'))
    expect(tick(dialog, 'Ben Diaz, member')).toHaveAccessibleDescription('In Alpha')
    await user.click(tick(dialog, 'Ben Diaz, member'))
    expect(tick(dialog, 'Ben Diaz, member')).toHaveAccessibleDescription('Moves from Alpha')
    expect(chosen(dialog, 'members')).toHaveTextContent('Ben DiazMoves from Alpha')
    await user.click(within(dialog).getByRole('button', { name: 'Add team' }))

    expect(await screen.findByText('Team added.')).toBeInTheDocument()
    expect(api.callsTo('POST /api/admin/teams')[0].body).toEqual({ name: 'New', leadIds: ['a'], memberIds: ['b'], confirm: false })
  })

  it('keeps an inactive member until they are taken out, and asks before removing later assignments', async () => {
    const user = userEvent.setup()
    const api = serve({
      'PUT /api/admin/teams/t1': (request: MockRequest) =>
        (request.body as { confirm: boolean }).confirm
          ? alpha
          : jsonResponse(409, { title: 'This removes 1 later assignment.', needsConfirmation: true, dates: ['2027-01-04'] }),
    })
    renderApp('/teams')
    await user.click(await screen.findByRole('button', { name: 'Edit Alpha' }))
    const dialog = await screen.findByRole('dialog', { name: 'Edit Alpha' })
    expect(tick(dialog, 'Olga Old, member')).toBeChecked()
    expect(tick(dialog, 'Olga Old, member')).toHaveAccessibleDescription('Inactive account')
    expect(tick(dialog, 'Olga Old, lead')).toBeDisabled()

    await user.click(tick(dialog, 'Ben Diaz, member'))
    await user.click(within(dialog).getByRole('button', { name: 'Save' }))

    const question = await screen.findByRole('dialog', { name: 'Remove Ben Diaz?' })
    expect(within(question).getByRole('listitem')).toHaveTextContent('Mon, Jan 4, 2027')
    await user.click(within(question).getByRole('button', { name: 'Remove Ben Diaz' }))

    expect(await screen.findByText('Team saved.')).toBeInTheDocument()
    expect(api.callsTo('PUT /api/admin/teams/t1')[1].body).toEqual({ name: 'Alpha', leadIds: ['a'], memberIds: ['o'], confirm: true })
  })

  it('lists everyone once by name, and always shows who is chosen', async () => {
    const user = userEvent.setup()
    serve()
    renderApp('/teams')
    await user.click(await screen.findByRole('button', { name: 'Edit Alpha' }))
    const dialog = await screen.findByRole('dialog', { name: 'Edit Alpha' })
    const list = within(dialog).getByRole('list', { name: 'People' })
    const names = () => within(list).getAllByRole('listitem').map((row) => row.querySelector('.team-pick__name')!.firstChild!.textContent)

    expect(names()).toEqual(['Ana Cruz', 'Ben Diaz', 'Cara Lim', 'Olga Old'])
    expect(chosen(dialog, 'leads')).toHaveTextContent('Leads 1Ana Cruz')
    expect(chosen(dialog, 'members')).toHaveTextContent('Members 2Ben DiazOlga Old')

    await user.click(tick(dialog, 'Cara Lim, member'))
    await user.click(tick(dialog, 'Ana Cruz, lead'))
    expect(names()).toHaveLength(4)
    expect(chosen(dialog, 'leads')).toHaveTextContent('Leads 0None yet')
    expect(chosen(dialog, 'members')).toHaveTextContent('Members 3Ben DiazCara LimOlga Old')
  })

  it('searches a long list, and keeps ticks that the search hides', async () => {
    const user = userEvent.setup()
    const more = Array.from({ length: 6 }, (_, i) => ({ id: `m${i}`, name: `More ${i}`, username: `m${i}`, teamId: null, teamName: null }))
    const api = serve({ 'GET /api/admin/teams': () => ({ ...data, people: [...data.people, ...more] }), 'PUT /api/admin/teams/t1': () => alpha })
    renderApp('/teams')
    await user.click(await screen.findByRole('button', { name: 'Edit Alpha' }))
    const dialog = await screen.findByRole('dialog', { name: 'Edit Alpha' })
    const search = within(dialog).getByRole('searchbox', { name: 'Search people' })

    await user.type(search, 'more 3{Enter}')
    expect(within(dialog).getAllByRole('checkbox')).toHaveLength(2)
    await user.click(tick(dialog, 'More 3, member'))
    await user.clear(search)
    await user.type(search, 'zzz')
    expect(within(dialog).getByText('Nobody matches.')).toBeInTheDocument()
    expect(chosen(dialog, 'members')).toHaveTextContent('More 3')
    await user.click(within(dialog).getByRole('button', { name: 'Save' }))

    expect(await screen.findByText('Team saved.')).toBeInTheDocument()
    expect(api.callsTo('PUT /api/admin/teams/t1')).toHaveLength(1)
    expect(api.callsTo('PUT /api/admin/teams/t1')[0].body).toEqual({ name: 'Alpha', leadIds: ['a'], memberIds: ['b', 'o', 'm3'], confirm: false })
  })

  it('shows a name error under the field', async () => {
    const user = userEvent.setup()
    serve({ 'POST /api/admin/teams': () => jsonResponse(400, { errors: { name: ['Name is required.'] } }) })
    renderApp('/teams')
    await screen.findByRole('table', { name: 'Teams' })
    await user.click(screen.getByRole('button', { name: 'Add team' }))
    const dialog = await screen.findByRole('dialog')
    await user.click(within(dialog).getByRole('button', { name: 'Add team' }))

    await waitFor(() => expect(within(dialog).getByLabelText('Name')).toHaveAccessibleDescription('Name is required.'))
  })

  it('explains why a team with members cannot be archived, and confirms one without', async () => {
    const user = userEvent.setup()
    const api = serve({ 'POST /api/admin/teams/t2/archive': () => ({ ...beta, isArchived: true }) })
    renderApp('/teams')
    await user.click(await screen.findByRole('button', { name: 'Archive Alpha' }))
    const refusal = await screen.findByRole('dialog', { name: 'Alpha still has members' })
    expect(refusal).toHaveTextContent('Move its 2 members to another team first.')
    expect(within(refusal).queryByRole('button', { name: 'Archive team' })).not.toBeInTheDocument()
    await user.click(within(refusal).getByRole('button', { name: 'Close' }))

    await user.click(screen.getByRole('button', { name: 'Archive Beta' }))
    await user.click(within(await screen.findByRole('dialog', { name: 'Archive Beta?' })).getByRole('button', { name: 'Archive team' }))

    expect(await screen.findByText('Beta is archived.')).toBeInTheDocument()
    expect(api.callsTo('POST /api/admin/teams/t2/archive')).toHaveLength(1)
  })

  it('restores without asking', async () => {
    const user = userEvent.setup()
    serve({ 'POST /api/admin/teams/t3/restore': () => ({ ...gone, isArchived: false }) })
    renderApp('/teams')

    await user.click(await screen.findByRole('button', { name: 'Restore Gone' }))

    expect(await screen.findByText('Gone is active again.')).toBeInTheDocument()
  })

  it.each(['Lead', 'Member'] as const)('is closed to a %s', async (role) => {
    const api = mockApi({ ...signedIn(role) })
    renderApp('/teams')

    expect(await screen.findByRole('heading', { name: 'Access denied' })).toBeInTheDocument()
    expect(api.callsTo('GET /api/admin/teams')).toHaveLength(0)
  })
})
