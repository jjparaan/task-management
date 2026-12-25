import { useSyncExternalStore } from 'react'

/** From this width up the tables are tables; below it their rows are cards and the header row is hidden (see global.css). */
export const WIDE_TABLE = '(min-width: 720px)'

const supported = () => typeof window !== 'undefined' && typeof window.matchMedia === 'function'

/** Whether a CSS media query currently matches. Without matchMedia (e.g. jsdom) it reports `fallback`. */
export function useMediaQuery(query: string, fallback = true): boolean {
  return useSyncExternalStore(
    (notify) => {
      if (!supported()) return () => {}
      const list = window.matchMedia(query)
      list.addEventListener('change', notify)
      return () => list.removeEventListener('change', notify)
    },
    () => (supported() ? window.matchMedia(query).matches : fallback),
    () => fallback,
  )
}
