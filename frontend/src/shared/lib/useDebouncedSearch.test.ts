import { act, renderHook } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { useDebouncedSearch } from './useDebouncedSearch'

describe('useDebouncedSearch', () => {
  beforeEach(() => void vi.useFakeTimers())
  afterEach(() => void vi.useRealTimers())

  it('gives the trimmed term once typing pauses and says so once', () => {
    const onTerm = vi.fn()
    const { result } = renderHook(() => useDebouncedSearch(onTerm))

    act(() => result.current.setInput(' pc'))
    act(() => void vi.advanceTimersByTime(200))
    act(() => result.current.setInput(' pcm '))
    act(() => void vi.advanceTimersByTime(299))
    expect(result.current.term).toBe('')
    expect(onTerm).not.toHaveBeenCalled()

    act(() => void vi.advanceTimersByTime(1))
    expect(result.current.input).toBe(' pcm ')
    expect(result.current.term).toBe('pcm')
    expect(onTerm).toHaveBeenCalledTimes(1)
  })

  it('does nothing when only spaces were added, and clears at once', () => {
    const onTerm = vi.fn()
    const { result } = renderHook(() => useDebouncedSearch(onTerm))
    act(() => result.current.setInput('a'))
    act(() => void vi.advanceTimersByTime(300))
    act(() => result.current.setInput('a '))
    act(() => void vi.advanceTimersByTime(300))
    expect(onTerm).toHaveBeenCalledTimes(1)

    act(() => result.current.clear())
    expect(result.current).toMatchObject({ input: '', term: '' })
  })
})
