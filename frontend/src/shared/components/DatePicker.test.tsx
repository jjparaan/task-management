import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useState } from 'react'
import { describe, expect, it } from 'vitest'
import { DatePicker } from './DatePicker'
import { dayLabel } from '@/shared/test/datePicker'

function Harness({ initial = '', min = '2026-12-16', max = '2027-12-16', today = '2026-12-16', onPick }: {
  initial?: string
  min?: string
  max?: string
  today?: string
  onPick?: (value: string) => void
}) {
  const [value, setValue] = useState(initial)
  return (
    <>
      <label id="lbl" htmlFor="pick">
        Due date
      </label>
      <DatePicker
        id="pick"
        labelId="lbl"
        value={value}
        min={min}
        max={max}
        today={today}
        onChange={(picked) => {
          setValue(picked)
          onPick?.(picked)
        }}
      />
    </>
  )
}

const button = () => screen.getByRole('button', { name: /Due date/ })

describe('DatePicker', () => {
  it('is closed at first and its button is named by the label and the chosen date', () => {
    render(<Harness initial="2026-12-20" />)
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    expect(button()).toHaveAccessibleName('Due date Sun, Dec 20')
    expect(button()).toHaveAttribute('aria-expanded', 'false')
  })

  it('shows "Pick a date" when nothing is chosen', () => {
    render(<Harness />)
    expect(button()).toHaveTextContent('Pick a date')
  })

  it('opens on the chosen month, marks the chosen day and rings today', async () => {
    const user = userEvent.setup()
    render(<Harness initial="2027-01-05" />)
    await user.click(button())
    expect(screen.getByText('January 2027')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: dayLabel('2027-01-05') })).toHaveAttribute('aria-pressed', 'true')
    expect(button()).toHaveAttribute('aria-expanded', 'true')
  })

  it('opens on the month of today when nothing is chosen, with earlier days disabled', async () => {
    const user = userEvent.setup()
    render(<Harness />)
    await user.click(button())
    expect(screen.getByText('December 2026')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: dayLabel('2026-12-15') })).toBeDisabled()
    expect(screen.getByRole('button', { name: dayLabel('2026-12-16') })).toBeEnabled()
    expect(screen.getByRole('button', { name: 'Previous month' })).toBeDisabled()
  })

  it('stops paging after the last allowed month and disables days past max', async () => {
    const user = userEvent.setup()
    render(<Harness max="2027-01-10" />)
    await user.click(button())
    await user.click(screen.getByRole('button', { name: 'Next month' }))
    expect(screen.getByText('January 2027')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: dayLabel('2027-01-10') })).toBeEnabled()
    expect(screen.getByRole('button', { name: dayLabel('2027-01-11') })).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Next month' })).toBeDisabled()
  })

  it('picks a day, closes the calendar and returns focus to the button', async () => {
    const user = userEvent.setup()
    const picks: string[] = []
    render(<Harness onPick={(value) => picks.push(value)} />)
    await user.click(button())
    await user.click(screen.getByRole('button', { name: dayLabel('2026-12-24') }))

    expect(picks).toEqual(['2026-12-24'])
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    expect(button()).toHaveTextContent('Thu, Dec 24')
    expect(button()).toHaveFocus()
  })

  it('picks today with one button, from any month', async () => {
    const user = userEvent.setup()
    const picks: string[] = []
    render(<Harness initial="2027-03-05" onPick={(value) => picks.push(value)} />)
    await user.click(button())
    await user.click(screen.getByRole('button', { name: 'Today' }))

    expect(picks).toEqual(['2026-12-16'])
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    expect(button()).toHaveFocus()
  })

  it('has no Today button when today cannot be picked', async () => {
    const user = userEvent.setup()
    render(<Harness min="2027-01-01" />)
    await user.click(button())
    expect(screen.queryByRole('button', { name: 'Today' })).not.toBeInTheDocument()
  })

  it('moves by day, week and month with the keyboard and picks with Enter', async () => {
    const user = userEvent.setup()
    const picks: string[] = []
    render(<Harness onPick={(value) => picks.push(value)} />)
    await user.click(button())
    expect(screen.getByRole('button', { name: dayLabel('2026-12-16') })).toHaveFocus()

    await user.keyboard('{ArrowRight}')
    expect(screen.getByRole('button', { name: dayLabel('2026-12-17') })).toHaveFocus()
    await user.keyboard('{ArrowDown}')
    expect(screen.getByRole('button', { name: dayLabel('2026-12-24') })).toHaveFocus()
    await user.keyboard('{ArrowLeft}{ArrowUp}')
    expect(screen.getByRole('button', { name: dayLabel('2026-12-16') })).toHaveFocus()
    await user.keyboard('{PageDown}')
    expect(screen.getByText('January 2027')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: dayLabel('2027-01-16') })).toHaveFocus()
    await user.keyboard('{Enter}')
    expect(picks).toEqual(['2027-01-16'])
  })

  it('does not move the keyboard focus onto a day before min', async () => {
    const user = userEvent.setup()
    render(<Harness />)
    await user.click(button())
    await user.keyboard('{ArrowLeft}{ArrowUp}')
    expect(screen.getByRole('button', { name: dayLabel('2026-12-16') })).toHaveFocus()
  })

  it('starts the week on Monday, as the calendar does', async () => {
    const user = userEvent.setup()
    const { container } = render(<Harness />)
    await user.click(button())
    expect([...container.querySelectorAll('.datepicker__weekday')].map((day) => day.textContent)).toEqual(['Mo', 'Tu', 'We', 'Th', 'Fr', 'Sa', 'Su'])
    // From Wednesday, December 16, to the 23rd and then to that week's ends.
    await user.keyboard('{ArrowDown}{Home}')
    expect(screen.getByRole('button', { name: dayLabel('2026-12-21') })).toHaveFocus()
    await user.keyboard('{End}')
    expect(screen.getByRole('button', { name: dayLabel('2026-12-27') })).toHaveFocus()
  })

  it('closes on Escape and returns focus to the button', async () => {
    const user = userEvent.setup()
    render(<Harness />)
    await user.click(button())
    await user.keyboard('{Escape}')
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    expect(button()).toHaveFocus()
  })

  it('closes when focus leaves the picker', async () => {
    const user = userEvent.setup()
    render(
      <>
        <Harness />
        <button type="button">Elsewhere</button>
      </>,
    )
    await user.click(button())
    await user.click(screen.getByRole('button', { name: 'Elsewhere' }))
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
  })
})
