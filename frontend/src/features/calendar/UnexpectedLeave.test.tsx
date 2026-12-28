import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { LeaveDay } from './types'
import { signedIn } from '@/shared/test/auth'
import { calendar, calendarTeam } from '@/shared/test/calendar'
import { dayLabel } from '@/shared/test/datePicker'
import { jsonResponse, mockApi } from '@/shared/test/mockApi'
import { renderApp } from '@/shared/test/render'

afterEach(() => vi.unstubAllGlobals())

const LEAVE = '/api/calendar/t1/unexpected-leave'
const ben = { userId: 'u2', name: 'Ben Diaz', days: 2 }
const cara = { userId: 'u3', name: 'Cara Lim', days: 3 }
const today: LeaveDay = { date: '2027-01-11', free: [ben, cara], suggestedUserId: 'u2' }

/** January with Cara assigned today (the 11th) and Ben on unexpected leave on the 18th. */
function month() {
  const base = calendar()
  return {
    ...base,
    days: base.days.map((day) =>
      day.date === '2027-01-11'
        ? { ...day, people: [{ userId: 'u3', name: 'Cara Lim', source: 'Auto' as const }] }
        : day.date === '2027-01-18'
          ? { ...day, onLeave: ['u2'] }
          : day,
    ),
  }
}

function serve(routes: Parameters<typeof mockApi>[0] = {}) {
  return mockApi({
    ...signedIn('Lead', 'Ana Cruz'),
    'GET /api/calendar/teams': () => [calendarTeam()],
    'GET /api/calendar/t1': month,
    [`GET ${LEAVE}`]: () => [today],
    [`POST ${LEAVE}`]: () => ({ days: 1, covered: 1 }),
    ...routes,
  })
}

async function openIt(user: ReturnType<typeof userEvent.setup>, at = '2027-01') {
  renderApp(`/scheduler?team=t1&month=${at}`)
  const button = await screen.findByRole('button', { name: 'Add unexpected leave' })
  await waitFor(() => expect(button).toBeEnabled())
  await user.click(button)
  return screen.findByRole('dialog', { name: 'Add unexpected leave' })
}

describe('unexpected leave', () => {
  it('starts on today, lists whoever is on today first, and saves the suggested cover', async () => {
    const user = userEvent.setup()
    const api = serve()
    const dialog = await openIt(user)

    expect(within(dialog).getByRole('button', { name: /^From/ })).toHaveTextContent('Mon, Jan 11')
    const member = within(dialog).getByLabelText('Member')
    expect(within(member).getAllByRole('option').map((option) => option.textContent)).toEqual(['Choose a member', 'Cara Lim (assigned today)', 'Ana Cruz', 'Ben Diaz'])
    await user.selectOptions(member, 'u1')
    expect(await within(dialog).findByLabelText('Mon, Jan 11, 2027')).toHaveDisplayValue('Ben Diaz, 2 days this month')
    await user.click(within(dialog).getByRole('button', { name: 'Add leave' }))

    expect(await screen.findByText('Added leave for Ana Cruz.')).toBeInTheDocument()
    expect(api.callsTo(`POST ${LEAVE}`)[0].body).toEqual({ userId: 'u1', from: '2027-01-11', to: '2027-01-11', covers: [{ date: '2027-01-11', userId: 'u2' }] })
  })

  it('takes another cover or none, and says when a day has no replacement', async () => {
    const user = userEvent.setup()
    const api = serve({ [`GET ${LEAVE}`]: () => [today, { ...today, date: '2027-01-12' }], [`POST ${LEAVE}`]: () => ({ days: 2, covered: 1 }) })
    const dialog = await openIt(user)
    await user.selectOptions(within(dialog).getByLabelText('Member'), 'u1')
    await user.click(within(dialog).getByRole('button', { name: /^To/ }))
    expect(within(dialog).getByRole('button', { name: dayLabel('2027-01-10') })).toBeDisabled()
    await user.click(within(dialog).getByRole('button', { name: dayLabel('2027-01-12') }))
    await user.selectOptions(await within(dialog).findByLabelText('Mon, Jan 11, 2027'), 'u3')
    await user.selectOptions(within(dialog).getByLabelText('Tue, Jan 12, 2027'), 'No replacement')
    await user.click(within(dialog).getByRole('button', { name: 'Add leave' }))

    expect(await screen.findByText('Added leave for Ana Cruz. 1 day has no replacement.')).toBeInTheDocument()
    expect(api.callsTo(`POST ${LEAVE}`)[0].body).toMatchObject({
      to: '2027-01-12',
      covers: [
        { date: '2027-01-11', userId: 'u3' },
        { date: '2027-01-12', userId: null },
      ],
    })
  })

  it('needs a member, and says when nobody has to cover', async () => {
    const user = userEvent.setup()
    const api = serve({ [`GET ${LEAVE}`]: () => [] })
    const dialog = await openIt(user)
    await user.click(within(dialog).getByRole('button', { name: 'Add leave' }))
    expect(within(dialog).getByText('Choose a member.')).toBeInTheDocument()
    expect(api.callsTo(`POST ${LEAVE}`)).toHaveLength(0)

    await user.selectOptions(within(dialog).getByLabelText('Member'), 'u1')
    expect(await within(dialog).findByText('Ana Cruz is not assigned then, so nobody has to cover.')).toBeInTheDocument()
  })

  it('offers who is free now after the calendar changed', async () => {
    const user = userEvent.setup()
    let asked = 0
    serve({
      [`GET ${LEAVE}`]: () => (asked++ === 0 ? [today] : [{ ...today, free: [cara], suggestedUserId: 'u3' }]),
      [`POST ${LEAVE}`]: () => jsonResponse(409, { title: 'The schedule changed in the meantime. Check who covers and save again.' }),
    })
    const dialog = await openIt(user)
    await user.selectOptions(within(dialog).getByLabelText('Member'), 'u1')
    await within(dialog).findByLabelText('Mon, Jan 11, 2027')
    await user.click(within(dialog).getByRole('button', { name: 'Add leave' }))

    expect(await within(dialog).findByRole('alert')).toHaveTextContent('The schedule changed in the meantime.')
    await waitFor(() => expect(within(dialog).getByLabelText('Mon, Jan 11, 2027')).toHaveDisplayValue('Cara Lim, 3 days this month'))
  })

  it('is marked apart from planned days off, on the calendar and in each list', async () => {
    const user = userEvent.setup()
    serve({ 'POST /api/calendar/t1/days-off/remove': () => ({ days: 1 }) })
    const dialog = await openIt(user)
    expect(screen.getByText('Unexpected leave: Ben Diaz')).toBeInTheDocument()

    const recorded = within(within(dialog).getByRole('region', { name: 'Recorded in January 2027' }))
    expect(recorded.getAllByRole('button').map((button) => button.getAttribute('aria-label'))).toEqual(['Remove Ben Diaz, Mon, Jan 18'])
    await user.click(recorded.getByRole('button'))
    expect(await screen.findByText('Removed 1 day of leave for Ben Diaz. Anyone covering stays assigned.')).toBeInTheDocument()
    await user.click(within(dialog).getByRole('button', { name: 'Cancel' }))

    await user.click(screen.getByRole('button', { name: 'Add days off' }))
    const planned = within(await screen.findByRole('region', { name: 'Recorded in January 2027' }))
    expect(planned.getAllByRole('button').map((button) => button.getAttribute('aria-label'))).toEqual(['Remove Ben Diaz, Fri, Jan 15', 'Remove Ben Diaz, Tue, Jan 19'])
  })

  it('is not offered for a month that has passed', async () => {
    serve({ 'GET /api/calendar/t1': () => ({ ...month(), month: '2026-12' }) })
    renderApp('/scheduler?team=t1&month=2026-12')
    const daysOff = await screen.findByRole('button', { name: 'Add days off' })
    await waitFor(() => expect(daysOff).toBeEnabled())
    expect(screen.queryByRole('button', { name: 'Add unexpected leave' })).not.toBeInTheDocument()
  })
})
