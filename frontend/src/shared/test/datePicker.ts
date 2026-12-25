import { screen } from '@testing-library/react'
import type { UserEvent } from '@testing-library/user-event'

const longDate = new Intl.DateTimeFormat('en-US', { month: 'long', day: 'numeric', year: 'numeric', timeZone: 'UTC' })

/** The accessible name of a calendar day button, e.g. "December 21, 2026". */
export const dayLabel = (iso: string): string => longDate.format(new Date(`${iso}T00:00:00Z`))

/** Picks a day (yyyy-MM-dd) in the themed calendar: opens it if needed, pages to the month, clicks the day. */
export async function pickDate(user: UserEvent, iso: string, button: string | RegExp) {
  if (!screen.queryByRole('dialog', { name: 'Choose a date' })) await user.click(screen.getByRole('button', { name: button }))
  for (let month = 0; month < 14 && !screen.queryByRole('button', { name: dayLabel(iso) }); month++) {
    await user.click(screen.getByRole('button', { name: 'Next month' }))
  }
  await user.click(screen.getByRole('button', { name: dayLabel(iso) }))
}
