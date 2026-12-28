import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { Calendar } from './types'
import { signedIn } from '@/shared/test/auth'
import { calendar, calendarTeam, plan } from '@/shared/test/calendar'
import { jsonResponse, mockApi } from '@/shared/test/mockApi'
import { renderApp } from '@/shared/test/render'
import { stubPhone } from '@/shared/test/screenWidth'

// jsdom has no pointer events.
beforeEach(() => vi.stubGlobal('PointerEvent', class extends MouseEvent {}))
afterEach(() => {
  vi.unstubAllGlobals()
  Reflect.deleteProperty(document, 'elementFromPoint')
})

const MONTH = 'GET /api/calendar/t1'
const SAVE = 'PUT /api/calendar/t1/days'
const URL = '/scheduler?team=t1&month=2027-01'

function serve(routes: Parameters<typeof mockApi>[0] = {}, canManage = true) {
  return mockApi({
    ...signedIn(canManage ? 'Lead' : 'Member', 'Ana Cruz'),
    'GET /api/calendar/teams': () => [calendarTeam({ canManage })],
    [MONTH]: () => calendar({ canManage }),
    [SAVE]: () => null,
    ...routes,
  })
}
const table = () => screen.findByRole('table', { name: 'Alpha, January 2027' })
const cell = (day: number) => screen.getAllByRole('cell').find((td) => td.querySelector('.cal-day__open, .cal-day__number')?.textContent === String(day))!
const person = (day: number, name: string) => within(cell(day)).getByText(name).closest('li')!

/** Presses the mouse on a name and moves it. jsdom has no layout, so what lies under the pointer is given. */
function hold(from: HTMLElement, to: HTMLElement, distance = 100) {
  Object.defineProperty(document, 'elementFromPoint', { configurable: true, value: () => to })
  fireEvent.pointerDown(from, { button: 0, buttons: 1, clientX: 200, clientY: 300 })
  fireEvent.pointerMove(from, { buttons: 1, clientX: 200 + distance, clientY: 300 })
}
function release(on: HTMLElement) {
  fireEvent.pointerUp(on, { button: 0, clientX: 300, clientY: 300 })
  fireEvent.click(on) // as a browser does after a release
}
function drag(from: HTMLElement, to: HTMLElement) {
  hold(from, to)
  const note = to.closest('td')!.querySelector('.cal-drop')
  const seen = { accepted: note !== null && !note.classList.contains('cal-drop--no'), note: note?.textContent }
  release(to)
  return seen
}

describe('dragging names', () => {
  it('moves a name to another day, warns that the first is short, and saves only when told', async () => {
    let month: Calendar = calendar()
    const api = serve({
      [MONTH]: () => month,
      [SAVE]: () => {
        month = { ...month, days: month.days.map((day) => (day.date === '2027-01-13' ? { ...day, people: calendar().days[13].people.slice(0, 1) } : day)) }
        return null
      },
    })
    const user = userEvent.setup()
    renderApp(URL)
    await table()

    expect(drag(person(12, 'Ana Cruz'), cell(13))).toEqual({ accepted: true, note: 'Move here' })

    const bar = await screen.findByRole('region', { name: 'Changes to January 2027' })
    expect(bar).toHaveTextContent('1 name moved. Nothing is saved yet.')
    expect(within(bar).getByRole('status')).toHaveTextContent('Tue, Jan 12 is short: 1 of 2.')
    expect(person(12, 'Ana Cruz')).toHaveTextContent('Removed')
    expect(person(13, 'Ana Cruz')).toHaveTextContent('New')
    expect(api.callsTo(SAVE)).toHaveLength(0)

    await user.type(within(bar).getByRole('textbox', { name: 'Ana Cruz: Tue, Jan 12 to Wed, Jan 13' }), 'Training on Tuesday')
    await user.click(within(bar).getByRole('button', { name: 'Save plan' }))
    expect(await screen.findByText('Plan saved.')).toBeInTheDocument()
    expect(api.callsTo(SAVE)[0].body).toEqual({
      notes: [{ userId: 'u1', from: '2027-01-12', to: '2027-01-13', swapWith: null, reason: 'Training on Tuesday' }],
      days: [
        { date: '2027-01-12', userIds: ['u2'], expectedUserIds: ['u1', 'u2'] },
        { date: '2027-01-13', userIds: ['u3', 'u1'], expectedUserIds: ['u3'] },
      ],
    })
    expect(bar).not.toBeInTheDocument()
  })

  it('swaps when dropped on a name, without a warning when nothing is off, and can be undone or discarded', async () => {
    const api = serve()
    const user = userEvent.setup()
    renderApp(URL)
    await table()

    expect(drag(person(12, 'Ana Cruz'), person(13, 'Cara Lim'))).toEqual({ accepted: true, note: 'Swap with Cara Lim' })
    const bar = await screen.findByRole('region', { name: 'Changes to January 2027' })
    expect(bar).toHaveTextContent('2 names moved.')
    expect(within(bar).queryByRole('status')).not.toBeInTheDocument()
    expect(person(12, 'Cara Lim')).toHaveTextContent('New')

    const why = within(bar).getByRole('textbox', { name: 'Ana Cruz (Tue, Jan 12) and Cara Lim (Wed, Jan 13) swapped' })
    await user.type(why, 'Asked')
    drag(person(13, 'Ana Cruz'), cell(20))
    expect(within(bar).getAllByRole('textbox')[0]).toHaveAccessibleName('Ana Cruz: Wed, Jan 13 to Wed, Jan 20')
    expect(within(bar).getByRole('status')).toHaveTextContent('Wed, Jan 13 is short: 0 of 2.')
    await user.click(within(bar).getByRole('button', { name: 'Undo last move' }))
    expect(within(bar).queryByRole('status')).not.toBeInTheDocument()
    expect(within(bar).getAllByRole('textbox')).toEqual([why])
    expect(why).toHaveValue('Asked')

    await user.click(within(bar).getByRole('button', { name: 'Discard' }))
    expect(bar).not.toBeInTheDocument()
    expect(screen.queryByText('New')).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Auto-assign' })).toBeInTheDocument()
    expect(api.callsTo(SAVE)).toHaveLength(0)
  })

  it('refuses a day off and says so, and a name put back leaves nothing to save', async () => {
    serve()
    renderApp(URL)
    await table()

    expect(drag(person(12, 'Ben Diaz'), cell(15))).toEqual({ accepted: false, note: 'Day off' })
    expect(drag(person(12, 'Ben Diaz'), cell(5))).toEqual({ accepted: false, note: 'Day has passed' })
    expect(screen.queryByRole('region', { name: /^Changes to/ })).not.toBeInTheDocument()

    drag(person(12, 'Ben Diaz'), cell(13))
    drag(within(cell(13)).getByText('Ben Diaz').closest('li')!, cell(12))
    expect(screen.queryByRole('region', { name: /^Changes to/ })).not.toBeInTheDocument()
  })

  it('works on an auto-assign plan and saves the moves with it', async () => {
    const api = serve({ 'POST /api/calendar/t1/auto-assign/preview': () => plan(), 'POST /api/calendar/t1/auto-assign': () => ({ added: 1, removed: 1 }) })
    const user = userEvent.setup()
    renderApp(URL)
    await user.click(await screen.findByRole('button', { name: 'Auto-assign' }))
    await user.click(await screen.findByRole('button', { name: 'Preview plan' }))
    const bar = await screen.findByRole('region', { name: 'Plan for January 2027' })

    drag(person(13, 'Ana Cruz'), cell(18))

    expect(bar).toHaveTextContent('This plan adds 1 assignment and removes 1 assignment, with 1 name moved by hand. Nothing is saved yet.')
    await user.click(within(bar).getByRole('button', { name: 'Save plan' }))
    expect(await screen.findByText('Plan saved.')).toBeInTheDocument()
    expect(api.callsTo('POST /api/calendar/t1/auto-assign')[0].body).toMatchObject({
      fingerprint: 'fp-1',
      // The reason is optional.
      notes: [{ userId: 'u1', from: '2027-01-13', to: '2027-01-18', swapWith: null, reason: null }],
      moves: [
        { date: '2027-01-13', userIds: ['u3'], expectedUserIds: ['u3', 'u1'] },
        { date: '2027-01-18', userIds: ['u1'], expectedUserIds: [] },
      ],
    })
    expect(api.callsTo(SAVE)).toHaveLength(0)
  })

  it('keeps the moves on fresh days when someone else changed the calendar, and shows why a save was refused', async () => {
    let month = calendar()
    const answers = [jsonResponse(409, { title: 'Someone else changed this schedule. Check your moves and save again.' }), jsonResponse(400, { title: 'Invalid', errors: { days: ['Ana Cruz was assigned on Wed, Jan 13, 2027 in another team.'] } })]
    const api = serve({
      [MONTH]: () => month,
      [SAVE]: () => {
        month = { ...month, days: month.days.map((day) => (day.date === '2027-01-13' ? { ...day, people: [] } : day)) }
        return answers.shift()
      },
    })
    const user = userEvent.setup()
    renderApp(URL)
    await table()
    drag(person(12, 'Ana Cruz'), cell(13))
    const bar = await screen.findByRole('region', { name: 'Changes to January 2027' })

    await user.click(within(bar).getByRole('button', { name: 'Save plan' }))
    expect(await within(bar).findByRole('alert')).toHaveTextContent('Someone else changed this schedule.')
    expect(within(cell(13)).queryByText('Cara Lim')).not.toBeInTheDocument()
    expect(person(13, 'Ana Cruz')).toHaveTextContent('New')

    await waitFor(() => expect(within(bar).getByRole('button', { name: 'Save plan' })).toBeEnabled())
    await user.click(within(bar).getByRole('button', { name: 'Save plan' }))
    await waitFor(() => expect(within(bar).getByRole('alert')).toHaveTextContent('Ana Cruz was assigned on Wed, Jan 13, 2027 in another team.'))
    expect((api.callsTo(SAVE)[1].body as { days: unknown[] }).days[1]).toEqual({ date: '2027-01-13', userIds: ['u1'], expectedUserIds: [] })
  })

  it('shows on both days, and beside the name, why it was moved', async () => {
    const note = { id: 'n1', userId: 'u1', name: 'Ana Cruz', from: '2027-01-18', to: '2027-01-12', swapWith: null, swapName: null, reason: 'Training on Monday', by: 'Paula Reyes', at: '2026-12-26T02:00:00Z' }
    const swap = { ...note, id: 'n2', from: '2027-01-13', to: '2027-01-14', swapWith: 'u3', swapName: 'Cara Lim', reason: null }
    serve({ [MONTH]: () => calendar({ notes: [note, swap] }) })
    const user = userEvent.setup()
    renderApp(URL)
    await table()
    expect(within(person(12, 'Ana Cruz')).getByTitle('Moved from Mon, Jan 18: Training on Monday')).toBeInTheDocument()
    expect(within(person(13, 'Cara Lim')).getByTitle('Moved from Thu, Jan 14')).toBeInTheDocument()
    expect(within(person(12, 'Ben Diaz')).queryByTitle(/Moved/)).not.toBeInTheDocument()

    const read = async (day: string) => {
      await user.click(screen.getByRole('button', { name: `Change ${day}` }))
      const text = (await screen.findByRole('region', { name: 'Notes' })).textContent
      await user.click(screen.getByRole('button', { name: 'Cancel' }))
      await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
      return text
    }
    expect(await read('Tue, Jan 12')).toMatch(/Ana Cruz moved here from Mon, Jan 18\..*Training on Monday.*Paula Reyes, .*2026/)
    expect(await read('Mon, Jan 18')).toContain('Ana Cruz moved to Tue, Jan 12.')
    expect(await read('Wed, Jan 13')).toMatch(/Cara Lim took the place of Ana Cruz, who moved to Thu, Jan 14\..*No reason given\./)
  })

  it('still opens the day when a name is clicked', async () => {
    serve()
    renderApp(URL)
    await table()
    await userEvent.setup().click(person(12, 'Ana Cruz'))
    expect(await screen.findByRole('dialog')).toHaveTextContent('Tue, Jan 12, 2027')
    expect(screen.queryByRole('region', { name: 'Notes' })).not.toBeInTheDocument()
  })

  it('shows the held name at the pointer, and Escape puts it back', async () => {
    serve()
    renderApp(URL)
    await table()
    const ana = person(12, 'Ana Cruz')
    hold(ana, cell(13))
    expect(document.querySelector('.cal-ghost')).toHaveTextContent('Ana Cruz')
    expect(ana).toHaveClass('cal-person--held')

    fireEvent.keyDown(document.body, { key: 'Escape' })
    expect(document.querySelector('.cal-ghost')).toBeNull()
    release(ana)
    expect(screen.queryByRole('region', { name: /^Changes to/ })).not.toBeInTheDocument()
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
  })

  it('takes a press that hardly moves for a click', async () => {
    serve()
    renderApp(URL)
    await table()
    const ana = person(12, 'Ana Cruz')
    hold(ana, ana, 3)
    expect(document.querySelector('.cal-ghost')).toBeNull()
    release(ana)
    expect(await screen.findByRole('dialog')).toHaveTextContent('Tue, Jan 12, 2027')
  })

  it('is not there for a member, for past days or on a phone', async () => {
    serve({}, false)
    const { unmount } = renderApp(URL)
    await table()
    expect(document.querySelector('.cal-person--pick')).toBeNull()
    expect(screen.queryByText(/^Drag a name/)).not.toBeInTheDocument()
    unmount()

    vi.restoreAllMocks()
    serve()
    const again = renderApp(URL)
    await table()
    expect(screen.getByText(/^Drag a name/)).toBeInTheDocument()
    expect(person(5, 'Ana Cruz')).not.toHaveClass('cal-person--pick')
    again.unmount()

    stubPhone()
    renderApp(URL)
    await screen.findByRole('list', { name: 'Alpha, January 2027' })
    expect(document.querySelector('.cal-person--pick')).toBeNull()
    expect(screen.queryByText(/^Drag a name/)).not.toBeInTheDocument()
  })
})
