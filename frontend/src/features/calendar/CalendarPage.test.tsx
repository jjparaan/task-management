import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { signedIn } from '@/shared/test/auth'
import { calendar, calendarTeam } from '@/shared/test/calendar'
import { dayLabel } from '@/shared/test/datePicker'
import { jsonResponse, mockApi } from '@/shared/test/mockApi'
import type { MockRequest } from '@/shared/test/mockApi'
import { renderApp } from '@/shared/test/render'
import { stubPhone } from '@/shared/test/screenWidth'

afterEach(() => vi.unstubAllGlobals())

const MONTH = 'GET /api/calendar/t1'
const DAY = 'PUT /api/calendar/t1/days/2027-01-13'
const OFF = '/api/calendar/t1/days-off'
const URL = '/scheduler?team=t1&month=2027-01'
type Routes = Parameters<typeof mockApi>[0]

function serve(role: 'SuperAdmin' | 'PM' | 'Lead' | 'Member' = 'Lead', routes: Routes = {}) {
  const canManage = role !== 'Member'
  return mockApi({
    ...signedIn(role, 'Ana Cruz'),
    'GET /api/calendar/teams': () => [calendarTeam({ canManage })],
    [MONTH]: () => calendar({ canManage }),
    ...routes,
  })
}

const cell = (day: number) =>
  within(screen.getByRole('table', { name: 'Alpha, January 2027' }))
    .getAllByRole('cell')
    .find((td) => td.querySelector('.cal-day__open, .cal-day__number')?.textContent === String(day))!
const openDay = async (user: ReturnType<typeof userEvent.setup>, label: string) => {
  await user.click(await screen.findByRole('button', { name: `Change ${label}` }))
  return screen.findByRole('dialog')
}

describe('the month', () => {
  it('shows people, holidays, days off and how many are there, in text', async () => {
    serve()
    renderApp(URL)
    await screen.findByRole('table', { name: 'Alpha, January 2027' })

    expect(cell(12)).toHaveTextContent('2 of 2')
    expect(cell(12)).toHaveTextContent('Ben Diaz')
    expect(within(cell(12)).getByText('You').closest('li')).toHaveTextContent('Ana Cruz')
    expect(cell(13)).toHaveTextContent('1 of 2')
    expect(cell(14)).toHaveTextContent('3 of 2 (more than needed)')
    expect(cell(15)).toHaveTextContent('Off: Ben Diaz')
    expect(cell(25)).toHaveTextContent('Founders Day')
    expect(cell(11)).toHaveAttribute('aria-current', 'date')
  })

  it('counts only today and later, and does not call an empty weekend or holiday short', async () => {
    serve()
    renderApp(URL)
    await screen.findByRole('table', { name: 'Alpha, January 2027' })

    expect(cell(5)).not.toHaveTextContent(' of 2') // passed
    expect(cell(11)).toHaveTextContent('0 of 2')
    expect(cell(16)).not.toHaveTextContent(' of 2') // Saturday
    expect(cell(25)).not.toHaveTextContent(' of 2') // holiday
  })

  it('lists everyone\'s totals', async () => {
    serve()
    renderApp(URL)

    const totals = await screen.findByRole('table', { name: 'Days per person' })

    expect(within(totals).getAllByRole('row').slice(1).map((row) => row.textContent)).toEqual(['Ana Cruz You30', 'Ben Diaz 20', 'Cara Lim 20'])
  })

  it('lets a member look but change nothing, and does not show who is off', async () => {
    serve('Member')
    renderApp(URL)
    await screen.findByRole('table', { name: 'Alpha, January 2027' })

    expect(screen.queryByRole('button', { name: /^Change / })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Auto-assign' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Add days off' })).not.toBeInTheDocument()
    expect(screen.queryByText(/^Off:/)).not.toBeInTheDocument()
  })

  it('is a list of days on a phone, with the same actions', async () => {
    stubPhone()
    const user = userEvent.setup()
    serve()
    renderApp(URL)

    const list = await screen.findByRole('list', { name: 'Alpha, January 2027' })
    expect(screen.queryByRole('table', { name: 'Alpha, January 2027' })).not.toBeInTheDocument()
    expect(list.querySelectorAll(':scope > li')).toHaveLength(31)
    await user.click(within(list).getByRole('button', { name: 'Change Wed, Jan 13' }))
    expect(await screen.findByRole('dialog', { name: 'Wed, Jan 13, 2027' })).toBeInTheDocument()
  })
})

describe('teams and months', () => {
  it('opens on your own team when the address names none, and asks for another when it is chosen', async () => {
    const user = userEvent.setup()
    const api = serve('PM', {
      'GET /api/calendar/teams': () => [calendarTeam({ id: 't0', name: 'Aardvark', isMine: false }), calendarTeam()],
      'GET /api/calendar/t0': () => calendar({ teamId: 't0', teamName: 'Aardvark' }),
    })
    renderApp('/scheduler?month=2027-01')

    await screen.findByRole('table', { name: 'Alpha, January 2027' })
    await user.selectOptions(screen.getByRole('combobox', { name: 'Team' }), 'Aardvark')

    expect(await screen.findByRole('table', { name: 'Aardvark, January 2027' })).toBeInTheDocument()
    expect(api.callsTo('GET /api/calendar/t0')[0].url.searchParams.get('month')).toBe('2027-01')
  })

  it('shows one team as text, not as a choice', async () => {
    serve()
    renderApp(URL)

    expect(await screen.findByText('Alpha')).toBeInTheDocument()
    expect(screen.queryByRole('combobox', { name: 'Team' })).not.toBeInTheDocument()
  })

  it('moves a month at a time and stops at the last month anyone can be assigned', async () => {
    const user = userEvent.setup()
    const api = serve('Lead', { [MONTH]: (request) => calendar({ month: request.url.searchParams.get('month')!, lastDay: '2027-02-28', days: [] }) })
    renderApp(URL)
    await screen.findByRole('table', { name: 'Alpha, January 2027' })

    await user.click(screen.getByRole('button', { name: 'Next month' }))

    expect(await screen.findByRole('heading', { name: 'February 2027' })).toBeInTheDocument()
    await waitFor(() => expect(api.callsTo(MONTH).slice(-1)[0].url.searchParams.get('month')).toBe('2027-02'))
    await waitFor(() => expect(screen.getByRole('button', { name: 'Next month' })).toBeDisabled())
  })

  it('offers no auto-assign for a month that has passed', async () => {
    serve('Lead', { [MONTH]: () => calendar({ month: '2026-12', days: [] }) })
    renderApp('/scheduler?team=t1&month=2026-12')

    // The buttons are in place before the month is, and wait for it.
    const daysOff = await screen.findByRole('button', { name: 'Add days off' })
    await waitFor(() => expect(daysOff).toBeEnabled())
    expect(screen.queryByRole('button', { name: 'Auto-assign' })).not.toBeInTheDocument()
  })

  it('tells someone without a team what to do, and a PM without any team where to start', async () => {
    serve('Member', { 'GET /api/calendar/teams': () => [] })
    const first = renderApp('/scheduler')
    expect(await screen.findByText('You are not in a team yet. Ask your PM to add you.')).toBeInTheDocument()
    first.unmount()

    serve('PM', { 'GET /api/calendar/teams': () => [] })
    renderApp('/scheduler')
    expect(await screen.findByRole('link', { name: 'Add a team' })).toHaveAttribute('href', '/teams')
  })

  it('shows no month until it is known that there is a team, so that someone without one never sees it flash by', async () => {
    let answer: (teams: ReturnType<typeof calendarTeam>[]) => void = () => {}
    const api = serve('PM', { 'GET /api/calendar/teams': () => new Promise<ReturnType<typeof calendarTeam>[]>((resolve) => (answer = resolve)) })
    renderApp('/scheduler')

    expect(await screen.findByText('Loading the Scheduler…')).toBeInTheDocument()
    expect(document.querySelector('.cal-grid, .cal-list, .cal-toolbar__month')).toBeNull()

    // Before the request is out there is nobody to answer.
    await waitFor(() => expect(api.callsTo('GET /api/calendar/teams')).toHaveLength(1))
    answer([])
    expect(await screen.findByRole('link', { name: 'Add a team' })).toBeInTheDocument()
  })

  it('says so when the calendar cannot be loaded', async () => {
    serve('Lead', { [MONTH]: () => jsonResponse(500, {}) })
    renderApp(URL)

    expect(await screen.findByRole('alert')).toHaveTextContent('Could not load the schedule. Please try again.')
  })
})

describe('changing a day', () => {
  it('ticks who is there, shows totals, does not offer someone who is off, and sends the names it started from', async () => {
    const user = userEvent.setup()
    const api = serve('Lead', { [DAY]: () => new Response(null, { status: 204 }) })
    renderApp(URL)
    const dialog = await openDay(user, 'Wed, Jan 13')

    expect(within(dialog).getByRole('checkbox', { name: 'Cara Lim' })).toBeChecked()
    expect(within(dialog).getByRole('checkbox', { name: 'Ana Cruz' })).toHaveAccessibleDescription('3 days this month')
    await user.click(within(dialog).getByRole('checkbox', { name: 'Ana Cruz' }))
    await user.click(within(dialog).getByRole('button', { name: 'Save' }))

    expect(await screen.findByText('Wed, Jan 13 saved.')).toBeInTheDocument()
    expect(api.callsTo(DAY)[0].body).toEqual({ userIds: ['u3', 'u1'], expectedUserIds: ['u3'] })
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    await waitFor(() => expect(api.callsTo(MONTH)).toHaveLength(2))
  })

  it('disables a member who is off and says why', async () => {
    const user = userEvent.setup()
    serve()
    renderApp(URL)
    const dialog = await openDay(user, 'Fri, Jan 15')

    expect(within(dialog).getByRole('checkbox', { name: 'Ben Diaz' })).toBeDisabled()
    expect(within(dialog).getByRole('checkbox', { name: 'Ben Diaz' })).toHaveAccessibleDescription('Day off')
  })

  it('shows the fresh names when someone else changed the day, and saves against those', async () => {
    const user = userEvent.setup()
    let changed = false
    const fresh = () => {
      const month = calendar()
      if (changed) month.days[12].people = [{ userId: 'u2', name: 'Ben Diaz', source: 'Manual' }]
      return month
    }
    const api = serve('Lead', {
      [MONTH]: fresh,
      [DAY]: () => {
        if (changed) return new Response(null, { status: 204 })
        changed = true
        return jsonResponse(409, { title: 'Someone else changed this day. Check it and save again.' })
      },
    })
    renderApp(URL)
    const dialog = await openDay(user, 'Wed, Jan 13')
    await user.click(within(dialog).getByRole('checkbox', { name: 'Ana Cruz' }))
    await user.click(within(dialog).getByRole('button', { name: 'Save' }))

    expect(await within(dialog).findByRole('alert')).toHaveTextContent('Someone else changed this day. Check it and save again.')
    await waitFor(() => expect(within(dialog).getByRole('checkbox', { name: 'Ben Diaz' })).toBeChecked())
    expect(within(dialog).getByRole('checkbox', { name: 'Cara Lim' })).not.toBeChecked()

    await user.click(within(dialog).getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    expect(api.callsTo(DAY)[1].body).toEqual({ userIds: ['u2'], expectedUserIds: ['u2'] })
  })
})

describe('days off', () => {
  async function fill(user: ReturnType<typeof userEvent.setup>) {
    await user.click(await screen.findByRole('button', { name: 'Add days off' }))
    const dialog = await screen.findByRole('dialog', { name: 'Add days off' })
    await user.selectOptions(within(dialog).getByLabelText('Member'), 'Ana Cruz')
    await user.click(within(dialog).getByRole('button', { name: /^From/ }))
    await user.click(await screen.findByRole('button', { name: dayLabel('2027-01-12') }))
    await user.click(within(dialog).getByRole('button', { name: 'Add days off' }))
    return dialog
  }

  it('adds one day unless To is changed', async () => {
    const user = userEvent.setup()
    const api = serve('Lead', { [`POST ${OFF}`]: () => ({ days: 1 }) })
    renderApp(URL)

    await fill(user)

    expect(await screen.findByText('Added 1 day off for Ana Cruz.')).toBeInTheDocument()
    expect(api.callsTo(`POST ${OFF}`)[0].body).toMatchObject({ userId: 'u1', from: '2027-01-12', to: '2027-01-12', confirm: false })
  })

  it('asks first when the member is assigned on those days, then repeats with the confirmation', async () => {
    const user = userEvent.setup()
    const api = serve('Lead', {
      [`POST ${OFF}`]: (request: MockRequest) =>
        (request.body as { confirm: boolean }).confirm
          ? { days: 1 }
          : jsonResponse(409, { title: 'This removes 1 assignment.', needsConfirmation: true, dates: ['2027-01-12'] }),
    })
    renderApp(URL)
    await fill(user)

    const question = await screen.findByRole('dialog', { name: 'Ana Cruz is already assigned' })
    expect(within(question).getByRole('listitem')).toHaveTextContent('Tue, Jan 12, 2027')
    await user.click(within(question).getByRole('button', { name: 'Add days off' }))

    expect(await screen.findByText('Added 1 day off for Ana Cruz.')).toBeInTheDocument()
    expect(api.callsTo(`POST ${OFF}`)).toHaveLength(2)
  })

  it('lists what is recorded this month in runs, and takes back only the days that are ticked', async () => {
    const user = userEvent.setup()
    const api = serve('Lead', { [`POST ${OFF}/remove`]: ({ body }) => ({ days: (body as { dates: string[] }).dates.length }) })
    renderApp(URL)
    await user.click(await screen.findByRole('button', { name: 'Add days off' }))
    const recorded = within(await screen.findByRole('region', { name: 'Recorded in January 2027' }))

    expect(recorded.getAllByRole('button').map((b) => b.getAttribute('aria-label'))).toEqual([
      'Remove Ben Diaz, Fri, Jan 15',
      'Remove Ben Diaz, Mon, Jan 18 to Tue, Jan 19',
    ])
    await user.click(recorded.getByRole('button', { name: 'Remove Ben Diaz, Mon, Jan 18 to Tue, Jan 19' }))

    // Nothing goes before days are ticked.
    const days = within(recorded.getByRole('group', { name: 'Which days to remove?' }))
    expect(days.getByRole('button', { name: 'Choose the days' })).toBeDisabled()
    await user.click(days.getByRole('checkbox', { name: 'All 2 days' }))
    expect(days.getByRole('button', { name: 'Remove 2 days' })).toBeEnabled()
    await user.click(days.getByRole('checkbox', { name: 'Mon, Jan 18' }))
    expect(days.getByRole('checkbox', { name: 'All 2 days' })).not.toBeChecked()
    await user.click(days.getByRole('button', { name: 'Remove 1 day' }))

    expect(await screen.findByText('Removed 1 day off for Ben Diaz.')).toBeInTheDocument()
    expect(recorded.queryByRole('group')).not.toBeInTheDocument()

    // A single day needs no choosing.
    await user.click(recorded.getByRole('button', { name: 'Remove Ben Diaz, Fri, Jan 15' }))
    await waitFor(() => expect(api.callsTo(`POST ${OFF}/remove`)).toHaveLength(2))
    expect(api.callsTo(`POST ${OFF}/remove`).map((call) => call.body)).toEqual([
      { userId: 'u2', dates: ['2027-01-19'] },
      { userId: 'u2', dates: ['2027-01-15'] },
    ])
  })
})
