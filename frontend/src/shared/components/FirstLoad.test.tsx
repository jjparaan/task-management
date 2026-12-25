import { act, render, screen } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { FirstLoad } from './FirstLoad'

const page = (pending: boolean) => (
  <FirstLoad pending={pending} label="Loading users…" shapes={<i data-testid="shape" />}>
    <p>Ana Cruz</p>
  </FirstLoad>
)
const wait = (ms: number) => act(() => vi.advanceTimersByTime(ms))
const around = (element: HTMLElement) => element.parentElement!

describe('FirstLoad', () => {
  beforeEach(() => vi.useFakeTimers())
  afterEach(() => vi.useRealTimers())

  it('tells screen readers at once, and hides the shapes from them', () => {
    render(page(true))
    expect(screen.getByRole('status')).toHaveTextContent('Loading users…')
    expect(around(screen.getByTestId('shape'))).toHaveAttribute('aria-hidden', 'true')
  })

  it('never shows the shapes, nor fades, when the load is quick', () => {
    const { rerender } = render(page(true))
    wait(150)
    expect(around(screen.getByTestId('shape'))).toHaveClass('shapes-waiting')
    rerender(page(false))
    expect(screen.queryByRole('status')).not.toBeInTheDocument()
    expect(around(screen.getByText('Ana Cruz'))).not.toHaveClass('fade-in')
    wait(1000)
    expect(around(screen.getByText('Ana Cruz'))).not.toHaveClass('fade-in')
  })

  it('shows the shapes when the load is slow, and fades into the content once', () => {
    const { rerender } = render(page(true))
    wait(200)
    expect(around(screen.getByTestId('shape'))).not.toHaveClass('shapes-waiting')
    rerender(page(false))
    expect(screen.queryByTestId('shape')).not.toBeInTheDocument()
    expect(around(screen.getByText('Ana Cruz'))).toHaveClass('fade-in')
    wait(200)
    expect(around(screen.getByText('Ana Cruz'))).not.toHaveClass('fade-in')
  })
})
