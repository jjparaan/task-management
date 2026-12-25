import { Fragment, createContext, useContext, useLayoutEffect, useMemo, useState } from 'react'
import type { ReactNode, RefObject } from 'react'

interface Closing {
  closing: boolean
  onClosed: () => void
}

const PresenceContext = createContext<Closing>({ closing: false, onClosed: () => {} })

/**
 * Keeps a panel on screen until its closing animation has ended: `<Presence>{open && <Panel />}</Presence>`.
 * While it closes, the panel stays as it was last drawn. Opening another one meanwhile starts afresh, with no old state.
 */
export function Presence({ children }: { children: ReactNode }) {
  const [last, setLast] = useState<{ node: ReactNode; key: number; closing: boolean }>({ node: null, key: 0, closing: false })

  // Derived during render, so a panel never spends a frame half open or half closed.
  if (children && (children !== last.node || last.closing)) {
    setLast({ node: children, key: last.closing || !last.node ? last.key + 1 : last.key, closing: false })
  } else if (!children && last.node && !last.closing) {
    setLast({ ...last, closing: true })
  }

  const { key, closing } = last
  const value = useMemo<Closing>(
    () => ({ closing, onClosed: () => setLast((now) => (now.closing && now.key === key ? { ...now, node: null, closing: false } : now)) }),
    [closing, key],
  )
  return (
    <PresenceContext.Provider value={value}>
      <Fragment key={key}>{last.node}</Fragment>
    </PresenceContext.Provider>
  )
}

/**
 * For the panel inside a Presence: true while it closes. It is taken away when the animations on `panel` (and in it) have
 * ended, or at once when there are none, as with reduced motion.
 */
export function useClosing(panel: RefObject<HTMLElement | null>): boolean {
  const { closing, onClosed } = useContext(PresenceContext)
  useLayoutEffect(() => {
    if (!closing) return
    const animations = panel.current?.getAnimations?.({ subtree: true }) ?? []
    if (animations.length === 0) return onClosed()
    // The timer covers a background tab, where animations stand still.
    const timer = window.setTimeout(onClosed, 400)
    void Promise.allSettled(animations.map((animation) => animation.finished)).then(onClosed)
    return () => window.clearTimeout(timer)
  }, [closing, onClosed, panel])
  return closing
}
