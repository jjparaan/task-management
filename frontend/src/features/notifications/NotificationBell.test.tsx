import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import type { Notifications } from './types'
import { signedIn } from '@/shared/test/auth'
import { calendar, calendarTeam } from '@/shared/test/calendar'
import { mockApi } from '@/shared/test/mockApi'
import { myMonth } from '@/shared/test/myCalendar'
import { renderApp } from '@/shared/test/render'

const LIST = 'GET /api/notifications'
const READ = 'POST /api/notifications/read'
const READ_ALL = 'POST /api/notifications/read-all'

const january = { teamId: 't1', teamName: 'Alpha', month: '2027-01' }
const february = { teamId: 't2', teamName: 'Beta', month: '2027-02' }

/** A server that remembers what was read. */
function serve(items = [{ ...january, read: false }, { ...february, read: false }], routes: Parameters<typeof mockApi>[0] = {}, role: 'Lead' | 'Member' = 'Lead') {
  let list = items
  const answer = (): Notifications => ({ items: list, reminders: [], unreadCount: list.filter((i) => !i.read).length, totalCount: list.length })
  return mockApi({
    ...signedIn(role),
    'GET /api/calendar/teams': () => [calendarTeam(), calendarTeam({ id: 't2', name: 'Beta', isMine: false })],
    'GET /api/calendar/t1': () => calendar(),
    'GET /api/calendar/t2': () => calendar({ teamId: 't2', teamName: 'Beta', month: '2027-02', days: [] }),
    [LIST]: answer,
    [READ]: ({ body }) => {
      const key = body as { teamId: string; month: string }
      list = list.map((i) => (i.teamId === key.teamId && i.month === key.month ? { ...i, read: true } : i))
      return new Response(null, { status: 204 })
    },
    [READ_ALL]: () => {
      list = list.map((i) => ({ ...i, read: true }))
      return new Response(null, { status: 204 })
    },
    ...routes,
  })
}

const start = () => renderApp('/scheduler?team=t1&month=2027-01')
const panel = () => screen.queryByRole('region', { name: 'Notifications' })

describe('the notification bell', () => {
  it('counts what is unread and says which team has nobody in which month', async () => {
    const user = userEvent.setup()
    serve([{ ...january, read: false }, { ...february, read: true }])
    start()
    await user.click(await screen.findByRole('button', { name: 'Notifications, 1 unread' }))

    const rows = within(panel()!).getAllByRole('listitem')
    expect(rows.map((row) => row.textContent)).toEqual(['Alpha: nobody is assigned in January 2027 (unread)', 'Beta: nobody is assigned in February 2027'])
    expect(rows.map((row) => row.classList.contains('bell__item--unread'))).toEqual([true, false])
  })

  it('opens the month of the row chosen, marks it read and closes', async () => {
    const user = userEvent.setup()
    const api = serve()
    start()
    await user.click(await screen.findByRole('button', { name: 'Notifications, 2 unread' }))
    await user.click(within(panel()!).getByRole('link', { name: /^Beta/ }))

    expect(await screen.findByRole('heading', { name: 'February 2027' })).toBeInTheDocument()
    expect(panel()).not.toBeInTheDocument()
    expect(await screen.findByRole('button', { name: 'Notifications, 1 unread' })).toBeInTheDocument()
    expect(api.callsTo(READ)[0].body).toEqual({ teamId: 't2', month: '2027-02' })
  })

  it('marks all as read at once, before the server answers, and keeps the focus in the panel', async () => {
    const user = userEvent.setup()
    let finish = () => {}
    const api = serve(undefined, { [READ_ALL]: () => new Promise((resolve) => (finish = () => resolve(new Response(null, { status: 204 })))) })
    start()
    await user.click(await screen.findByRole('button', { name: 'Notifications, 2 unread' }))
    await user.click(screen.getByRole('button', { name: 'Mark all as read' }))

    expect(await screen.findByRole('button', { name: 'Notifications' })).toBeInTheDocument()
    expect(within(panel()!).queryByText('(unread)')).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Mark all as read' })).toBeDisabled()
    expect(screen.getByRole('heading', { name: 'Notifications' })).toHaveFocus()
    finish()
    await waitFor(() => expect(api.callsTo(LIST).length).toBeGreaterThan(1))
  })

  it('says so when there is nothing, and closes with Escape and a click elsewhere', async () => {
    const user = userEvent.setup()
    serve([])
    start()
    const bell = await screen.findByRole('button', { name: 'Notifications' })
    await user.click(bell)
    expect(within(panel()!).getByText('No new notifications')).toBeInTheDocument()

    await user.keyboard('{Escape}')
    expect(panel()).not.toBeInTheDocument()
    expect(bell).toHaveFocus()

    await user.click(bell)
    await user.click(screen.getByRole('heading', { name: 'Scheduler' }))
    expect(panel()).not.toBeInTheDocument()
  })

  it('says how many there are when the list is cut short', async () => {
    const user = userEvent.setup()
    serve(undefined, { [LIST]: () => ({ items: [{ ...january, read: false }], reminders: [], unreadCount: 120, totalCount: 120 }) })
    start()
    const bell = await screen.findByRole('button', { name: 'Notifications, 120 unread' })
    expect(bell).toHaveTextContent('99+')
    await user.click(bell)
    expect(within(panel()!).getByText('Showing the first 1 of 120')).toBeInTheDocument()
  })

  it('looks again when the calendar changed', async () => {
    const user = userEvent.setup()
    const api = serve(undefined, { 'POST /api/calendar/t1/clear': () => ({ removed: 6 }) })
    start()
    await screen.findByRole('button', { name: 'Notifications, 2 unread' })
    const before = api.callsTo(LIST).length
    const clear = await screen.findByRole('button', { name: 'Clear January 2027' })
    await waitFor(() => expect(clear).toBeEnabled())
    await user.click(clear)
    await user.click(await screen.findByRole('button', { name: 'Clear month' }))

    await waitFor(() => expect(api.callsTo(LIST).length).toBe(before + 1))
  })

  it('puts reminders that are due before the empty months, for everyone, and opens the day of the one chosen', async () => {
    const user = userEvent.setup()
    const report = { entryId: 'e1', title: 'Send report', date: '2027-01-15', time: '15:00', read: false }
    let reminders = [report, { entryId: 'e2', title: 'Pay rent', date: '2027-01-05', time: null, read: true }]
    const api = serve(
      undefined,
      {
        [LIST]: () => ({ items: [{ ...january, read: false }], reminders, unreadCount: 1 + reminders.filter((r) => !r.read).length, totalCount: 3 }),
        'POST /api/notifications/reminders/read': () => {
          reminders = reminders.map((r) => ({ ...r, read: true }))
          return new Response(null, { status: 204 })
        },
        'GET /api/my-calendar': () => myMonth(),
      },
      'Member',
    )
    start()
    await user.click(await screen.findByRole('button', { name: 'Notifications, 2 unread' }))
    expect(within(panel()!).getAllByRole('listitem').map((row) => row.textContent)).toEqual([
      'Reminder: Send report, Fri, Jan 15, 3:00 PM (unread)',
      'Alpha: nobody is assigned in January 2027 (unread)',
      'Reminder: Pay rent, Tue, Jan 5',
    ])

    await user.click(within(panel()!).getByRole('link', { name: /Send report/ }))
    expect(await screen.findByRole('dialog', { name: 'Fri, Jan 15, 2027' })).toBeInTheDocument()
    expect(api.callsTo('POST /api/notifications/reminders/read')[0].body).toEqual({ entryId: 'e1', date: '2027-01-15' })
    expect(await screen.findByRole('button', { name: 'Notifications, 1 unread' })).toBeInTheDocument()
  })
})
