import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { signedIn } from '@/shared/test/auth'
import { calendar, calendarTeam, plan } from '@/shared/test/calendar'
import { jsonResponse, mockApi } from '@/shared/test/mockApi'
import { renderApp } from '@/shared/test/render'

const PREVIEW = 'POST /api/calendar/t1/auto-assign/preview'
const SAVE = 'POST /api/calendar/t1/auto-assign'
type User = ReturnType<typeof userEvent.setup>

function serve(routes: Parameters<typeof mockApi>[0] = {}) {
  return mockApi({
    ...signedIn('Lead', 'Ana Cruz'),
    'GET /api/calendar/teams': () => [calendarTeam()],
    'GET /api/calendar/t1': (request) => calendar({ month: request.url.searchParams.get('month')! }),
    [PREVIEW]: () => plan(),
    [SAVE]: () => ({ added: 1, removed: 1 }),
    ...routes,
  })
}

async function options(user: User) {
  renderApp('/scheduler?team=t1&month=2027-01')
  await user.click(await screen.findByRole('button', { name: 'Auto-assign' }))
  return screen.findByRole('dialog', { name: 'Auto-assign January 2027' })
}
async function previewed(user: User) {
  await user.click(within(await options(user)).getByRole('button', { name: 'Preview plan' }))
  return screen.findByRole('region', { name: 'Plan for January 2027' })
}
const day = (number: number) =>
  screen.getAllByRole('cell').find((td) => td.querySelector('.cal-day__open, .cal-day__number')?.textContent === String(number))!

describe('auto-assign', () => {
  it('leaves weekends and holidays out, and keeps what is there, unless told otherwise', async () => {
    const user = userEvent.setup()
    const api = serve()
    const dialog = await options(user)
    expect(within(dialog).getByRole('switch', { name: 'Include weekends' })).not.toBeChecked()
    expect(within(dialog).getByRole('switch', { name: 'Include holidays' })).not.toBeChecked()
    expect(within(dialog).getByRole('radio', { name: 'Fill empty places' })).toBeChecked()

    await user.click(within(dialog).getByRole('button', { name: 'Preview plan' }))

    await screen.findByRole('region', { name: 'Plan for January 2027' })
    expect(api.callsTo(PREVIEW)[0].body).toEqual({ month: '2027-01', includeWeekends: false, includeHolidays: false, mode: 'FillEmpty' })
  })

  it('sends the choices that were made', async () => {
    const user = userEvent.setup()
    const api = serve()
    const dialog = await options(user)
    await user.click(within(dialog).getByRole('switch', { name: 'Include weekends' }))
    await user.click(within(dialog).getByRole('switch', { name: 'Include holidays' }))
    await user.click(within(dialog).getByRole('radio', { name: 'Redo auto-assigned days' }))
    await user.click(within(dialog).getByRole('button', { name: 'Preview plan' }))

    await screen.findByRole('region', { name: 'Plan for January 2027' })
    expect(api.callsTo(PREVIEW)[0].body).toEqual({ month: '2027-01', includeWeekends: true, includeHolidays: true, mode: 'StartOver' })
  })

  it('previews on the calendar without saving: new and removed in text, short days, and the totals it would give', async () => {
    const user = userEvent.setup()
    const api = serve()
    const bar = await previewed(user)

    expect(bar).toHaveTextContent('This plan adds 1 assignment and removes 1 assignment. Nothing is saved yet.')
    expect(within(bar).getByRole('list', { name: 'Short days' })).toHaveTextContent('Fri, Jan 15: 1 of 2')
    expect(within(day(13)).getByText('New').closest('li')).toHaveTextContent('Ana Cruz')
    expect(day(13)).toHaveTextContent('2 of 2')
    expect(within(day(12)).getByText('Removed').closest('li')).toHaveTextContent('Ben Diaz')
    expect(day(12)).toHaveTextContent('1 of 2')
    expect(screen.getByRole('table', { name: 'Days per person with this plan' })).toHaveTextContent('Ana Cruz You4 (was 3)')
    expect(api.callsTo(SAVE)).toHaveLength(0)
    // The plan is saved or discarded first.
    expect(screen.queryByRole('button', { name: /^Change / })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Auto-assign' })).not.toBeInTheDocument()
  })

  it('saves exactly the plan on screen', async () => {
    const user = userEvent.setup()
    const api = serve()
    await user.click(within(await previewed(user)).getByRole('button', { name: 'Save plan' }))

    expect(await screen.findByText('Plan saved.')).toBeInTheDocument()
    expect(api.callsTo(SAVE)[0].body).toEqual({ month: '2027-01', includeWeekends: false, includeHolidays: false, mode: 'FillEmpty', fingerprint: 'fp-1', moves: [], notes: [] })
    expect(screen.queryByRole('region', { name: /^Plan for/ })).not.toBeInTheDocument()
    await waitFor(() => expect(api.callsTo('GET /api/calendar/t1')).toHaveLength(2))
  })

  it('keeps the plan on screen until the saved month has arrived, so the days never go back to how they were', async () => {
    let saved = false
    let arrive = () => {}
    const month = calendar()
    const after = { ...month, days: month.days.map((d) => (d.date === '2027-01-13' ? { ...d, people: [...d.people, { userId: 'u1', name: 'Ana Cruz', source: 'Auto' as const }] } : d)) }
    const api = serve({
      'GET /api/calendar/t1': () => (saved ? new Promise((resolve) => (arrive = () => resolve(after))) : month),
      [SAVE]: () => {
        saved = true
        return { added: 1, removed: 1 }
      },
    })
    const user = userEvent.setup()
    const bar = await previewed(user)
    const seen: number[] = []
    const watch = new MutationObserver(() => screen.queryByRole('table', { name: 'Alpha, January 2027' }) && seen.push(within(day(13)).queryAllByText('Ana Cruz').length))
    watch.observe(document.body, { childList: true, subtree: true, characterData: true })

    await user.click(within(bar).getByRole('button', { name: 'Save plan' }))
    await waitFor(() => expect(api.callsTo('GET /api/calendar/t1')).toHaveLength(2))
    expect(within(day(13)).getByText('Ana Cruz')).toBeInTheDocument()
    expect(screen.queryByText('Plan saved.')).not.toBeInTheDocument()

    arrive()
    expect(await screen.findByText('Plan saved.')).toBeInTheDocument()
    watch.disconnect()
    expect(bar).not.toBeInTheDocument()
    expect(new Set(seen)).toEqual(new Set([1]))
  })

  it('discards without sending anything', async () => {
    const user = userEvent.setup()
    const api = serve()
    await user.click(within(await previewed(user)).getByRole('button', { name: 'Discard' }))

    expect(screen.queryByText('New')).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Auto-assign' })).toBeInTheDocument()
    expect(api.callsTo(SAVE)).toHaveLength(0)
  })

  it('shows a fresh plan when the calendar changed meanwhile, and saves that one', async () => {
    const user = userEvent.setup()
    let previews = 0
    const api = serve({
      [PREVIEW]: () => plan({ fingerprint: `fp-${++previews}` }),
      [SAVE]: (request) =>
        (request.body as { fingerprint: string }).fingerprint === 'fp-1'
          ? jsonResponse(409, { title: 'The schedule changed. Check the new plan.' })
          : { added: 1, removed: 1 },
    })
    const bar = await previewed(user)
    await user.click(within(bar).getByRole('button', { name: 'Save plan' }))

    expect(await within(bar).findByRole('alert')).toHaveTextContent('The schedule changed. Check the new plan.')
    await waitFor(() => expect(within(bar).getByRole('button', { name: 'Save plan' })).toBeEnabled())
    await user.click(within(bar).getByRole('button', { name: 'Save plan' }))

    expect(await screen.findByText('Plan saved.')).toBeInTheDocument()
    expect(api.callsTo(SAVE).map((call) => (call.body as { fingerprint: string }).fingerprint)).toEqual(['fp-1', 'fp-2'])
  })

  it('asks before leaving the month with an unsaved plan', async () => {
    const user = userEvent.setup()
    serve()
    await previewed(user)

    await user.click(screen.getByRole('button', { name: 'Next month' }))
    await user.click(within(await screen.findByRole('dialog', { name: 'Discard this plan?' })).getByRole('button', { name: 'Keep looking' }))
    expect(screen.getByRole('region', { name: 'Plan for January 2027' })).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Next month' }))
    await user.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Discard plan' }))
    expect(await screen.findByRole('heading', { name: 'February 2027' })).toBeInTheDocument()
    expect(screen.queryByRole('region', { name: /^Plan for/ })).not.toBeInTheDocument()
  })

  it('says when there is nothing to add, and offers only Close', async () => {
    const user = userEvent.setup()
    serve({ [PREVIEW]: () => plan({ added: [], removed: [], shortDays: [] }) })
    const bar = await previewed(user)

    expect(bar).toHaveTextContent('Every day is already filled. There is nothing to add.')
    expect(within(bar).queryByRole('button', { name: 'Save plan' })).not.toBeInTheDocument()
    expect(within(bar).getByRole('button', { name: 'Close' })).toBeInTheDocument()
  })

  it('shows the server\'s reason when no plan can be made', async () => {
    const user = userEvent.setup()
    serve({ [PREVIEW]: () => jsonResponse(409, { title: 'This team has no active members to assign.' }) })
    const dialog = await options(user)
    await user.click(within(dialog).getByRole('button', { name: 'Preview plan' }))

    expect(await within(dialog).findByRole('alert')).toHaveTextContent('This team has no active members to assign.')
  })
})
