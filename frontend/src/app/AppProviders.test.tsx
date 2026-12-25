import { onlineManager, useMutation } from '@tanstack/react-query'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it } from 'vitest'
import { AppProviders } from './AppProviders'

afterEach(() => onlineManager.setOnline(true))

function SaveButton() {
  const save = useMutation({ mutationFn: () => Promise.reject(new TypeError('Failed to fetch')) })
  return (
    <>
      <button type="button" onClick={() => save.mutate()}>
        Save
      </button>
      {save.isError && <p role="alert">Could not save.</p>}
    </>
  )
}

describe('AppProviders', () => {
  it('fails a change at once when offline instead of queuing it to send later', async () => {
    render(
      <AppProviders>
        <SaveButton />
      </AppProviders>,
    )
    onlineManager.setOnline(false)

    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Could not save.')
  })
})
