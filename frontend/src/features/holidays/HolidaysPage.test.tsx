import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import type { Holiday } from './types'
import { todayInManila } from '@/shared/lib/format'
import { signedIn } from '@/shared/test/auth'
import { dayLabel } from '@/shared/test/datePicker'
import { jsonResponse, mockApi } from '@/shared/test/mockApi'
import { renderApp } from '@/shared/test/render'

const LIST = 'GET /api/admin/holidays'
const year = Number(todayInManila().slice(0, 4))
const rizal: Holiday = { id: 'h1', date: '2027-12-30', name: 'Rizal Day' }
const labor: Holiday = { id: 'h2', date: '2027-05-01', name: 'Labor Day' }

function serve(routes: Parameters<typeof mockApi>[0] = {}, holidays = [rizal, labor]) {
  return mockApi({ ...signedIn('PM'), [LIST]: () => holidays, ...routes })
}

describe('HolidaysPage', () => {
  it('lists this year in date order with the weekday, and asks for another year when it is chosen', async () => {
    const user = userEvent.setup()
    const api = serve()
    renderApp('/holidays')
    const table = await screen.findByRole('table', { name: `Holidays in ${year}` })

    const rows = within(table).getAllByRole('row').slice(1)
    expect(rows[0]).toHaveTextContent('May 1, 2027')
    expect(rows[0]).toHaveTextContent('Saturday')
    expect(rows[1]).toHaveTextContent('Rizal Day')
    expect(api.callsTo(LIST)[0].url.searchParams.get('year')).toBe(String(year))

    await user.selectOptions(screen.getByRole('combobox', { name: 'Year' }), String(year + 1))
    await waitFor(() => expect(api.callsTo(LIST).slice(-1)[0].url.searchParams.get('year')).toBe(String(year + 1)))
  })

  it('keeps the old rows until the chosen year has loaded, and never calls it empty meanwhile', async () => {
    const user = userEvent.setup()
    let answer: (holidays: Holiday[]) => void = () => {}
    const api = serve({
      [LIST]: (request) =>
        request.url.searchParams.get('year') === String(year) ? [rizal] : new Promise<Holiday[]>((resolve) => (answer = resolve)),
    })
    renderApp('/holidays')
    await screen.findByText('Rizal Day')
    await user.selectOptions(screen.getByRole('combobox', { name: 'Year' }), String(year + 1))
    await waitFor(() => expect(api.callsTo(LIST)).toHaveLength(2))
    expect(screen.getByText('Rizal Day')).toBeInTheDocument()

    answer([])
    expect(await screen.findByText(/^No holidays in/)).toBeInTheDocument()
    expect(screen.queryByText('Rizal Day')).not.toBeInTheDocument()
  })

  it('adds a holiday in the year on screen', async () => {
    const user = userEvent.setup()
    const api = serve({ 'POST /api/admin/holidays': () => rizal })
    renderApp('/holidays')
    await user.click(await screen.findByRole('button', { name: 'Add holiday' }))
    const dialog = await screen.findByRole('dialog', { name: `Add a holiday in ${year}` })
    await user.type(within(dialog).getByLabelText('Name'), 'Town fiesta')
    const today = todayInManila()
    await user.click(within(dialog).getByRole('button', { name: /^Date/ }))
    await user.click(await screen.findByRole('button', { name: dayLabel(today) }))
    await user.click(within(dialog).getByRole('button', { name: 'Add holiday' }))

    expect(await screen.findByText('Holiday added.')).toBeInTheDocument()
    expect(api.callsTo('POST /api/admin/holidays')[0].body).toEqual({ date: today, name: 'Town fiesta' })
  })

  it('shows a taken date under the date', async () => {
    const user = userEvent.setup()
    serve({ 'PUT /api/admin/holidays/h1': () => jsonResponse(400, { errors: { date: ['This date already has a holiday.'] } }) })
    renderApp('/holidays')
    await user.click(await screen.findByRole('button', { name: 'Edit Rizal Day' }))
    const dialog = await screen.findByRole('dialog', { name: 'Edit Rizal Day' })
    await user.click(within(dialog).getByRole('button', { name: 'Save' }))

    expect(await within(dialog).findByText('This date already has a holiday.')).toBeInTheDocument()
  })

  it('adds the usual holidays that are still ticked, and not those already listed', async () => {
    const user = userEvent.setup()
    const api = serve({
      'GET /api/admin/holidays/usual': () => [
        { date: `${year}-01-01`, name: "New Year's Day", alreadyListed: false },
        { date: `${year}-05-01`, name: 'Labor Day', alreadyListed: true },
        { date: `${year}-06-12`, name: 'Independence Day', alreadyListed: false },
      ],
      'POST /api/admin/holidays/bulk': () => ({ added: 1, skipped: 0 }),
    })
    renderApp('/holidays')
    await user.click(await screen.findByRole('button', { name: 'Add usual holidays' }))
    const dialog = await screen.findByRole('dialog', { name: `Usual holidays in ${year}` })
    const labor = await within(dialog).findByRole('checkbox', { name: 'Labor Day' })
    expect(labor).toBeDisabled()
    expect(labor).not.toBeChecked()
    expect(within(dialog).getByRole('button', { name: 'Add 2 holidays' })).toBeEnabled()

    await user.click(within(dialog).getByRole('checkbox', { name: 'Independence Day' }))
    await user.click(within(dialog).getByRole('button', { name: 'Add 1 holiday' }))

    expect(await screen.findByText('Added 1 holiday.')).toBeInTheDocument()
    expect(api.callsTo('POST /api/admin/holidays/bulk')[0].body).toEqual({ holidays: [{ date: `${year}-01-01`, name: "New Year's Day" }] })
  })

  it('asks before deleting, naming the holiday and what happens', async () => {
    const user = userEvent.setup()
    const api = serve({ 'DELETE /api/admin/holidays/h1': () => new Response(null, { status: 204 }) })
    renderApp('/holidays')
    await user.click(await screen.findByRole('button', { name: 'Delete Rizal Day' }))
    const dialog = await screen.findByRole('dialog', { name: 'Delete Rizal Day?' })
    expect(dialog).toHaveTextContent('People already assigned that day stay.')
    await user.click(within(dialog).getByRole('button', { name: 'Delete holiday' }))

    expect(await screen.findByText('Holiday deleted.')).toBeInTheDocument()
    expect(api.callsTo('DELETE /api/admin/holidays/h1')).toHaveLength(1)
  })

  it('points an empty year at the usual holidays', async () => {
    serve({}, [])
    renderApp('/holidays')

    expect(await screen.findByText(/No holidays in \d{4} yet/)).toBeInTheDocument()
  })
})
