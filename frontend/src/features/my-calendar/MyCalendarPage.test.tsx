import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { MyEntry, MyEntryInput } from './types'
import { signedIn } from '@/shared/test/auth'
import { pickDate } from '@/shared/test/datePicker'
import { jsonResponse, mockApi } from '@/shared/test/mockApi'
import { myEntry, myMonth } from '@/shared/test/myCalendar'
import { renderApp } from '@/shared/test/render'
import { stubPhone } from '@/shared/test/screenWidth'

// jsdom has no pointer events. The message with Undo captures the pointer when it is pressed.
beforeEach(() => {
  vi.stubGlobal('PointerEvent', class extends MouseEvent {})
  Element.prototype.setPointerCapture = () => {}
})
afterEach(() => {
  vi.unstubAllGlobals()
  Reflect.deleteProperty(document, 'elementFromPoint')
  Reflect.deleteProperty(Element.prototype, 'setPointerCapture')
})

const ADD = 'POST /api/my-calendar/entries'
const CHANGE = 'PUT /api/my-calendar/entries/e1'
const DELETE = 'DELETE /api/my-calendar/entries/e1'

/** A server that keeps one-date entries. */
function serve(entries: MyEntry[] = [], routes: Parameters<typeof mockApi>[0] = {}) {
  let kept = entries
  return mockApi({
    ...signedIn('Member', 'Ana Cruz', []),
    'GET /api/my-calendar': () => myMonth({ entries: kept }),
    [ADD]: ({ body }) => {
      kept = [...kept, myEntry({ ...(body as MyEntryInput), id: 'new' })]
      return { id: 'new' }
    },
    [CHANGE]: ({ body }) => {
      kept = kept.map((entry) => (entry.id === 'e1' ? myEntry({ ...(body as MyEntryInput), id: 'e1' }) : entry))
      return { id: 'e1' }
    },
    [DELETE]: () => {
      kept = kept.filter((entry) => entry.id !== 'e1')
      return new Response(null, { status: 204 })
    },
    ...routes,
  })
}
const start = () => renderApp('/my-calendar?month=2027-01')
const table = () => screen.findByRole('table', { name: 'My Calendar, January 2027' })
const cell = (day: number) => screen.getAllByRole('cell').find((td) => td.querySelector('.cal-day__open')?.textContent === String(day))!
const texts = (day: number) => within(cell(day)).queryAllByRole('listitem').map((item) => item.textContent)

describe('the month', () => {
  it('shows days from the Scheduler, holidays and own entries, and says who can see them', async () => {
    serve([
      myEntry({ date: '2027-01-12', time: '15:00', repeat: 'Monthly' }),
      myEntry({ id: 'e2', kind: 'Note', title: 'Idea', date: '2027-01-12' }),
    ])
    start()
    await table()

    expect(texts(12)).toEqual(['Assigned: Alpha', 'Reminder: 3:00 PM Send report, every month', 'Note: Idea'])
    expect(texts(18)).toEqual(['Day off'])
    expect(within(cell(25)).getByText('Founders Day')).toBeInTheDocument()
    expect(screen.getByText(/Only you can see your reminders and notes/)).toBeInTheDocument()
  })

  it('shows five entries on a day, and all of them in its window', async () => {
    const user = userEvent.setup()
    serve(Array.from({ length: 7 }, (_, i) => myEntry({ id: `n${i}`, kind: 'Note', title: `Note ${i}`, details: i === 6 ? 'The last one' : null })))
    start()
    await table()
    expect(texts(15)).toHaveLength(5)
    expect(within(cell(15)).getByText('2 more')).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Open Fri, Jan 15' }))
    const day = screen.getByRole('dialog', { name: 'Fri, Jan 15, 2027' })
    expect(within(day).getAllByRole('listitem')).toHaveLength(7)
    expect(within(day).getByText('The last one')).toBeInTheDocument()
  })

  it('is a list of days on a phone, without dragging', async () => {
    stubPhone()
    serve([myEntry()])
    start()
    const list = await screen.findByRole('list', { name: 'My Calendar, January 2027' })
    expect(within(list).getByRole('button', { name: 'Open Fri, Jan 15' })).toBeInTheDocument()
    expect(within(list).getByRole('button', { name: /Send report/ })).not.toHaveClass('my-entry--pick')
    expect(screen.queryByText(/Drag one/)).not.toBeInTheDocument()
  })
})

describe('adding and editing', () => {
  it('adds a reminder with the starting choice from System Config', async () => {
    const user = userEvent.setup()
    const api = serve()
    start()
    await table()
    await user.click(screen.getByRole('button', { name: 'Open Fri, Jan 15' }))
    await user.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Add reminder' }))

    const form = await screen.findByRole('dialog', { name: 'Add reminder' })
    expect(within(form).getByLabelText('Remind me')).toHaveDisplayValue('1 day before')
    await user.type(within(form).getByLabelText('Title'), ' Send report ')
    fireEvent.change(within(form).getByLabelText('Time (optional)'), { target: { value: '15:00' } })
    await user.selectOptions(within(form).getByLabelText('Repeat'), 'Every week')
    await pickDate(user, '2027-01-29', /Repeat until/)
    await user.click(within(form).getByRole('button', { name: 'Save' }))

    expect(await screen.findByText('Reminder saved for Fri, Jan 15, 2027.')).toBeInTheDocument()
    expect(api.callsTo(ADD)[0].body).toEqual({
      kind: 'Reminder', title: 'Send report', details: null, date: '2027-01-15', time: '15:00', daysBefore: 1, repeat: 'Weekly', until: '2027-01-29',
    })
    await waitFor(() => expect(texts(15)).toHaveLength(1))
  })

  it('offers an unusual starting choice too', async () => {
    const user = userEvent.setup()
    serve([], { 'GET /api/my-calendar': () => myMonth({ defaultDaysBefore: 5 }) })
    start()
    await table()
    await user.click(screen.getByRole('button', { name: 'Add reminder' }))
    expect(within(screen.getByLabelText('Remind me')).getAllByRole('option').map((o) => o.textContent)).toEqual([
      'On the day', '1 day before', '2 days before', '3 days before', '5 days before', '1 week before',
    ])
  })

  it('adds a note on a past day, where a reminder is not offered', async () => {
    const user = userEvent.setup()
    const api = serve()
    start()
    await table()
    await user.click(screen.getByRole('button', { name: 'Open Mon, Jan 4' }))
    expect(within(screen.getByRole('dialog')).queryByRole('button', { name: 'Add reminder' })).not.toBeInTheDocument()
    await user.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Add note' }))
    expect(screen.queryByLabelText('Remind me')).not.toBeInTheDocument()
    await user.type(await screen.findByLabelText('Title'), 'Idea')
    await user.click(screen.getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(api.callsTo(ADD)[0].body).toMatchObject({ kind: 'Note', title: 'Idea', date: '2027-01-04', daysBefore: 0, repeat: 'None' }))
  })

  it('edits a series from its first date, and shows what the server refuses beside its field', async () => {
    const user = userEvent.setup()
    const api = serve([myEntry({ firstDate: '2027-01-01', repeat: 'Weekly' })], {
      [CHANGE]: () => jsonResponse(400, { title: 'Invalid', errors: { title: ['Enter a title.'] } }),
    })
    start()
    await table()
    await user.click(screen.getByRole('button', { name: /Send report/ }))
    const form = screen.getByRole('dialog', { name: 'Edit reminder' })
    expect(form).toHaveTextContent('Changes apply to every date of this reminder.')
    await user.clear(within(form).getByLabelText('Title'))
    await user.click(within(form).getByRole('button', { name: 'Save' }))

    expect(await within(form).findByText('Enter a title.')).toBeInTheDocument()
    expect(api.callsTo(CHANGE)[0].body).toMatchObject({ date: '2027-01-01', repeat: 'Weekly' })
  })
})

describe('deleting', () => {
  async function openDelete(entry: MyEntry) {
    const user = userEvent.setup()
    const api = serve([entry])
    start()
    await table()
    await user.click(screen.getByRole('button', { name: /Send report/ }))
    await user.click(screen.getByRole('button', { name: 'Delete' }))
    return { user, api }
  }

  it('asks first', async () => {
    const { user, api } = await openDelete(myEntry())
    const question = await screen.findByRole('dialog', { name: 'Delete this reminder?' })
    expect(within(question).queryByRole('button', { name: 'All dates' })).not.toBeInTheDocument()
    await user.click(within(question).getByRole('button', { name: 'Delete reminder' }))
    expect(await screen.findByText('Reminder deleted.')).toBeInTheDocument()
    expect(api.callsTo(DELETE)[0].url.search).toBe('')
    await waitFor(() => expect(texts(15)).toEqual([]))
  })

  it('offers one date or all of them when it repeats', async () => {
    const { user, api } = await openDelete(myEntry({ repeat: 'Weekly' }))
    await user.click(await screen.findByRole('button', { name: 'Only Fri, Jan 15' }))
    await waitFor(() => expect(api.callsTo(DELETE)[0].url.search).toBe('?date=2027-01-15'))
  })
})

describe('dragging', () => {
  /** Presses the mouse on an entry and lets go over another day. jsdom has no layout, so what lies under the pointer is given. */
  function drag(from: HTMLElement, to: HTMLElement) {
    Object.defineProperty(document, 'elementFromPoint', { configurable: true, value: () => to })
    fireEvent.pointerDown(from, { button: 0, buttons: 1, clientX: 200, clientY: 300 })
    fireEvent.pointerMove(from, { buttons: 1, clientX: 300, clientY: 300 })
    const note = to.querySelector('.cal-drop')?.textContent
    fireEvent.pointerUp(to, { button: 0, clientX: 300, clientY: 300 })
    fireEvent.click(to)
    return note
  }

  it('saves the new day at once, and can be undone', async () => {
    const user = userEvent.setup()
    const api = serve([myEntry()])
    start()
    await table()
    expect(drag(screen.getByRole('button', { name: /Send report/ }), cell(20))).toBe('Move here')

    await waitFor(() => expect(texts(20)).toHaveLength(1))
    expect(await screen.findByText('Moved to Wed, Jan 20, 2027.')).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Undo' }))
    await waitFor(() => expect(texts(15)).toHaveLength(1))
    expect(api.callsTo(CHANGE).map((call) => (call.body as MyEntryInput).date)).toEqual(['2027-01-20', '2027-01-15'])
  })

  it('refuses a past day for a reminder but not for a note', async () => {
    const api = serve([myEntry(), myEntry({ id: 'e2', kind: 'Note', title: 'Idea' })], { 'PUT /api/my-calendar/entries/e2': () => ({ id: 'e2' }) })
    start()
    await table()
    expect(drag(screen.getByRole('button', { name: /Send report/ }), cell(4))).toBe('This day has passed')
    expect(drag(screen.getByRole('button', { name: /Idea/ }), cell(4))).toBe('Move here')
    await waitFor(() => expect(api.callsTo('PUT /api/my-calendar/entries/e2')).toHaveLength(1))
    expect(api.callsTo(CHANGE)).toHaveLength(0)
  })

  it('leaves out repeating reminders and those that have passed', async () => {
    serve([myEntry({ title: 'Weekly', repeat: 'Weekly' }), myEntry({ id: 'e2', title: 'Old', date: '2027-01-05' }), myEntry({ id: 'e3', title: 'Soon' })])
    start()
    await table()
    const picks = ['Weekly', 'Old', 'Soon'].map((name) => screen.getByRole('button', { name: new RegExp(name) }).classList.contains('my-entry--pick'))
    expect(picks).toEqual([false, false, true])
  })

  it('puts it back and says so when the save fails', async () => {
    serve([myEntry()], { [CHANGE]: () => jsonResponse(500, {}) })
    start()
    await table()
    drag(screen.getByRole('button', { name: /Send report/ }), cell(20))
    expect(await screen.findByText('Could not move it. Please try again.')).toBeInTheDocument()
    await waitFor(() => expect(texts(15)).toHaveLength(1))
  })
})
