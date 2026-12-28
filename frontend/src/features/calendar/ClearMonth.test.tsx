import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import type { Calendar } from './types'
import { signedIn } from '@/shared/test/auth'
import { calendar, calendarTeam } from '@/shared/test/calendar'
import { jsonResponse, mockApi } from '@/shared/test/mockApi'
import { renderApp } from '@/shared/test/render'

const MONTH = 'GET /api/calendar/t1'
const CLEAR = 'POST /api/calendar/t1/clear'

function serve(routes: Parameters<typeof mockApi>[0] = {}, canManage = true) {
  return mockApi({
    ...signedIn(canManage ? 'Lead' : 'Member', 'Ana Cruz'),
    'GET /api/calendar/teams': () => [calendarTeam({ canManage })],
    [MONTH]: () => calendar({ canManage }),
    [CLEAR]: () => ({ removed: 6 }),
    ...routes,
  })
}

/** January as in `calendar`, with nobody on the days from this one on. */
const emptyFrom = (day: number): Calendar => {
  const january = calendar()
  return { ...january, days: january.days.map((d) => (Number(d.date.slice(8)) >= day ? { ...d, people: [] } : d)) }
}

async function ask(user: ReturnType<typeof userEvent.setup>) {
  renderApp('/scheduler?team=t1&month=2027-01')
  const button = await screen.findByRole('button', { name: 'Clear January 2027' })
  await waitFor(() => expect(button).toBeEnabled())
  await user.click(button)
  return screen.findByRole('dialog', { name: 'Clear January 2027?' })
}

describe('clearing a month', () => {
  it('says how much goes and what stays, then sends the number it showed', async () => {
    const user = userEvent.setup()
    const api = serve()
    const dialog = await ask(user)

    // The 5th has passed: only the 12th, 13th and 14th count.
    expect(dialog).toHaveTextContent('This removes 6 assignments on 3 days for Alpha, including 6 set by hand. It cannot be undone.')
    expect(dialog).toHaveTextContent('Today and earlier days stay, and so do days off and holidays.')
    expect(api.callsTo(CLEAR)).toHaveLength(0)

    await user.click(within(dialog).getByRole('button', { name: 'Clear month' }))

    expect(await screen.findByText('January 2027 cleared.')).toBeInTheDocument()
    expect(api.callsTo(CLEAR)[0].body).toEqual({ month: '2027-01', expected: 6 })
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    await waitFor(() => expect(api.callsTo(MONTH)).toHaveLength(2))
  })

  it('removes nothing on Cancel', async () => {
    const user = userEvent.setup()
    const api = serve()
    await user.click(within(await ask(user)).getByRole('button', { name: 'Cancel' }))

    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    expect(api.callsTo(CLEAR)).toHaveLength(0)
  })

  it('shows the new number when the calendar changed meanwhile, and sends that one', async () => {
    const user = userEvent.setup()
    let loads = 0
    const api = serve({
      [MONTH]: () => (++loads === 1 ? calendar() : emptyFrom(14)),
      [CLEAR]: (request) =>
        (request.body as { expected: number }).expected === 6 ? jsonResponse(409, { title: 'The schedule changed. Check the new number.' }) : { removed: 3 },
    })
    const dialog = await ask(user)
    await user.click(within(dialog).getByRole('button', { name: 'Clear month' }))

    expect(await within(dialog).findByRole('alert')).toHaveTextContent('The schedule changed. Check the new number.')
    expect(dialog).toHaveTextContent('This removes 3 assignments on 2 days')
    await user.click(within(dialog).getByRole('button', { name: 'Clear month' }))

    expect(await screen.findByText('January 2027 cleared.')).toBeInTheDocument()
    expect(api.callsTo(CLEAR).map((call) => (call.body as { expected: number }).expected)).toEqual([6, 3])
  })

  it('has nothing to clear when nobody is assigned after today', async () => {
    const user = userEvent.setup()
    serve({ [MONTH]: () => emptyFrom(12) })
    const dialog = await ask(user)

    expect(dialog).toHaveTextContent('Nobody is assigned after today in this month.')
    expect(within(dialog).getByRole('button', { name: 'Clear month' })).toBeDisabled()
  })

  it('is not offered for a month that has passed, nor to someone who may only view', async () => {
    serve({ [MONTH]: () => calendar({ month: '2026-12', days: [] }) })
    const first = renderApp('/scheduler?team=t1&month=2026-12')
    const daysOff = await screen.findByRole('button', { name: 'Add days off' })
    await waitFor(() => expect(daysOff).toBeEnabled())
    expect(screen.queryByRole('button', { name: /^Clear/ })).not.toBeInTheDocument()
    first.unmount()

    serve({}, false)
    renderApp('/scheduler?team=t1&month=2027-01')
    expect(await screen.findByRole('table', { name: 'Alpha, January 2027' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /^Clear/ })).not.toBeInTheDocument()
  })
})
