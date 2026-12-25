import { screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { signedIn } from '@/shared/test/auth'
import { mockApi } from '@/shared/test/mockApi'
import { renderApp } from '@/shared/test/render'

describe('App', () => {
  it('shows "Page not found" inside the app for an unknown address, with a way back', async () => {
    mockApi(signedIn('Member'))

    renderApp('/nowhere')

    expect(await screen.findByRole('heading', { name: 'Page not found' })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Task Management' })).toHaveAttribute('href', '/')
    expect(screen.getByRole('link', { name: 'Back to home' })).toHaveAttribute('href', '/')
  })
})
