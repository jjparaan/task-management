import { useEffect, useRef, useState } from 'react'

const SEARCH_DEBOUNCE_MS = 300

/**
 * A search box that filters as you type: `input` is what the box shows, `term` is what to search for (trimmed, set once typing
 * pauses). `onTerm` runs when the term changes, for example to go back to page 1. `initial` is what the box starts with.
 */
export function useDebouncedSearch(onTerm?: () => void, initial = '') {
  const [input, setInput] = useState(initial)
  const [term, setTerm] = useState(initial)
  const notify = useRef(onTerm)
  useEffect(() => {
    notify.current = onTerm
  })

  useEffect(() => {
    const trimmed = input.trim()
    if (trimmed === term) return
    const timer = setTimeout(() => {
      setTerm(trimmed)
      notify.current?.()
    }, SEARCH_DEBOUNCE_MS)
    return () => clearTimeout(timer)
  }, [input, term])

  function clear() {
    setInput('')
    setTerm('')
  }

  return { input, setInput, term, clear }
}
