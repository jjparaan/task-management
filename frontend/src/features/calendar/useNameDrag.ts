import { useEffect, useLayoutEffect, useRef, useState } from 'react'
import type { PointerEvent as ReactPointerEvent } from 'react'
import type { Picked } from './moves'

export type Held = Picked & { name: string }

/** Where the pointer is: on a day, and maybe on a name there. */
export interface Over {
  date: string
  swapWith?: string
  name?: string
}

/** A press that moves less than this is a click. */
const SLACK = 5
/** This close to the top or bottom of the window, the page scrolls along: the closer, the faster. */
const EDGE = 56
const MAX_STEP = 8

/** The day and the name at a point, from `data-date`, `data-person` and `data-name`. */
function lookUp(x: number, y: number): Over | null {
  const element = document.elementFromPoint(x, y)
  const date = element?.closest<HTMLElement>('[data-date]')?.dataset.date
  if (!date) return null
  const person = element?.closest<HTMLElement>('[data-person]')
  return { date, swapWith: person?.dataset.person, name: person?.dataset.name }
}

/**
 * Dragging a name with the mouse or a pen, followed by the page itself from press to release. The browser's own drag and drop is
 * not used: it hands the drag to the system, which on some computers ends it as soon as it starts. Escape puts the name back.
 */
export function useNameDrag(onDrop: (held: Held, over: Over) => void) {
  const [held, setHeld] = useState<Held | null>(null)
  const [over, setOver] = useState<Over | null>(null)
  /** The name that follows the pointer. */
  const ghost = useRef<HTMLDivElement>(null)
  const point = useRef({ x: 0, y: 0 })
  const drop = useRef(onDrop)
  const stop = useRef<(() => void) | null>(null)

  const place = () => {
    if (ghost.current) ghost.current.style.transform = `translate(${point.current.x + 12}px, ${point.current.y - 38}px)`
  }
  useLayoutEffect(() => {
    drop.current = onDrop
  })
  useLayoutEffect(place, [held])
  useEffect(() => () => stop.current?.(), [])

  function onPress(event: ReactPointerEvent, name: Held) {
    if (event.button !== 0 || event.pointerType === 'touch') return
    stop.current?.()
    const start = { x: event.clientX, y: event.clientY }
    const listeners = new AbortController()
    const { signal } = listeners
    let phase: 'pressed' | 'dragging' | 'cancelled' = 'pressed'
    let frame = 0

    const look = () => {
      const next = lookUp(point.current.x, point.current.y)
      setOver((now) => (now?.date === next?.date && now?.swapWith === next?.swapWith ? now : next))
      return next
    }
    const scroll = () => {
      const { y } = point.current
      const depth = y < EDGE ? y - EDGE : Math.max(0, y - (window.innerHeight - EDGE))
      if (depth !== 0) {
        window.scrollBy({ top: Math.max(-1, Math.min(1, depth / EDGE)) * MAX_STEP, behavior: 'instant' })
        look()
      }
      frame = requestAnimationFrame(scroll)
    }
    const letGo = () => {
      cancelAnimationFrame(frame)
      document.body.classList.remove('is-dragging')
      setHeld(null)
      setOver(null)
    }
    const end = () => {
      listeners.abort()
      stop.current = null
      if (phase === 'dragging') letGo()
    }
    const cancel = () => {
      if (phase === 'dragging') letGo()
      phase = 'cancelled'
    }
    stop.current = end

    window.addEventListener(
      'pointermove',
      (move) => {
        if (move.buttons === 0) return end() // let go where the page could not see it
        point.current = { x: move.clientX, y: move.clientY }
        if (phase === 'pressed' && Math.hypot(move.clientX - start.x, move.clientY - start.y) >= SLACK) {
          phase = 'dragging'
          document.body.classList.add('is-dragging')
          setHeld(name)
          frame = requestAnimationFrame(scroll)
        }
        if (phase !== 'dragging') return
        place()
        look()
      },
      { signal },
    )
    window.addEventListener(
      'pointerup',
      (up) => {
        const was = phase
        point.current = { x: up.clientX, y: up.clientY }
        const target = was === 'dragging' ? look() : null
        end()
        if (was === 'pressed') return
        // The click that follows belongs to the drag: it must not open a day.
        const swallow = new AbortController()
        window.addEventListener('click', (click) => click.stopPropagation(), { capture: true, signal: swallow.signal })
        window.setTimeout(() => swallow.abort())
        if (target) drop.current(name, target)
      },
      { signal },
    )
    window.addEventListener('pointercancel', end, { signal })
    window.addEventListener('blur', cancel, { signal })
    window.addEventListener('keydown', (key) => key.key === 'Escape' && cancel(), { signal })
  }

  return { held, over, ghost, onPress }
}
