import { useEffect, useState } from 'react'
import type { ReactNode } from 'react'

/** How long a load may take before its grey shapes show. Without it, fast screens would flicker. */
const SHOW_AFTER_MS = 200

interface FirstLoadProps {
  pending: boolean
  /** Told to screen readers, which do not get the shapes: "Loading users…". */
  label: string
  /** Grey shapes in the layout of the content (see Shapes.tsx), so that nothing jumps when it arrives. */
  shapes: ReactNode
  /** The shapes sit in a frame that is already right (a month's dates): it shows at once, and only the shapes wait and fade. */
  framed?: boolean
  children?: ReactNode
}

/**
 * Stands in for content that is loading for the first time, then fades into it. The shapes take up their space from the
 * start but are seen only when the load is slow. For a new filter, sort or page, keep the old rows (`keepPreviousData`).
 */
export function FirstLoad({ pending, label, shapes, framed, children }: FirstLoadProps) {
  // Turns on when a load is slow, and off again once the content has faded in.
  const [slow, setSlow] = useState(false)
  useEffect(() => {
    if (slow === pending) return
    const timer = window.setTimeout(() => setSlow(pending), SHOW_AFTER_MS)
    return () => window.clearTimeout(timer)
  }, [pending, slow])

  const names = (state: string) => ['stack', framed && 'framed', state].filter(Boolean).join(' ')
  if (!pending) return <div className={names(slow ? 'fade-in' : '')}>{children}</div>
  return (
    <div>
      <p role="status" className="sr-only">
        {label}
      </p>
      <div aria-hidden="true" className={names(slow ? 'fade-in' : 'shapes-waiting')}>
        {shapes}
      </div>
    </div>
  )
}
