import { useEffect, useLayoutEffect, useRef } from 'react'
import type { ReactNode, RefObject } from 'react'
import { useClosing } from './Presence'
import { lockBodyScroll } from '@/shared/lib/scrollLock'

const focusable = 'a[href], button:not([disabled]), input:not([disabled]), select:not([disabled]), textarea:not([disabled]), [tabindex]:not([tabindex="-1"])'

// True for the rest of the commit in which a dialog went away: one that opens then takes its place (a form and its question).
let justReplaced = false

/** How far, in pixels, the dialog starts from its own place, towards the button that opened it. */
function towards(button: DOMRect, dialog: DOMRect) {
  const step = (distance: number) => Math.round(Math.max(-24, Math.min(24, distance / 12)))
  return {
    x: step(button.left + button.width / 2 - (dialog.left + dialog.width / 2)),
    y: step(button.top + button.height / 2 - (dialog.top + dialog.height / 2)),
  }
}

interface ModalProps {
  /** id of the heading inside `children` that names the dialog. */
  labelledBy: string
  onClose: () => void
  /** Where focus goes when the dialog closes (the control that opened it). Defaults to whatever had focus before it opened. */
  returnFocusTo?: RefObject<HTMLElement | null>
  /** Wider for a form in columns, so that it needs no scrolling on a normal screen. */
  size?: 'wide' | 'widest'
  children: ReactNode
}

/**
 * An accessible modal dialog: focus moves in when it opens, Tab stays inside, Escape or a click on the backdrop closes it,
 * and focus goes back to the opener afterwards. Render it next to (not inside) any form that opened it, inside a `Presence`
 * so that it can animate out: it grows from the button that opened it and shrinks back, or only fades on a phone.
 */
export function Modal({ labelledBy, onClose, returnFocusTo, size, children }: ModalProps) {
  const backdropRef = useRef<HTMLDivElement>(null)
  const dialogRef = useRef<HTMLDivElement>(null)
  const closing = useClosing(backdropRef)
  const opened = useRef(false)
  const pressedBackdrop = useRef(false)
  // Always call the latest onClose without re-running the focus effect on every render.
  const onCloseRef = useRef(onClose)
  useEffect(() => {
    onCloseRef.current = onClose
  })

  // Measured once, before the first paint, so the dialog never shows in its final place first. Nothing measures it again.
  useLayoutEffect(() => {
    const backdrop = backdropRef.current
    const dialog = dialogRef.current
    if (backdrop && dialog && !opened.current) {
      opened.current = true
      const active = document.activeElement
      const button = active instanceof HTMLElement && active !== document.body ? active : returnFocusTo?.current
      if (button?.isConnected && !justReplaced) {
        const from = towards(button.getBoundingClientRect(), dialog.getBoundingClientRect())
        dialog.style.setProperty('--from-x', `${from.x}px`)
        dialog.style.setProperty('--from-y', `${from.y}px`)
        dialog.dataset.grows = ''
      }
      if (!justReplaced) backdrop.dataset.opening = ''
    }
    return () => {
      justReplaced = true
      queueMicrotask(() => {
        justReplaced = false
      })
    }
  }, [returnFocusTo])

  // Focus and the page behind follow at once: they do not wait for the animation, opening or closing.
  useEffect(() => {
    const dialog = dialogRef.current
    if (!dialog || closing) return
    const opener = document.activeElement instanceof HTMLElement ? document.activeElement : null

    // Keep the page behind the dialog from scrolling while it is open; put back whatever was there.
    const unlockScroll = lockBodyScroll()

    const items = () => Array.from(dialog.querySelectorAll<HTMLElement>(focusable))
    items()[0]?.focus()

    function onKeyDown(event: KeyboardEvent) {
      if (event.key === 'Escape') {
        event.preventDefault()
        onCloseRef.current()
        return
      }
      if (event.key !== 'Tab') return
      const all = items()
      if (all.length === 0) return
      const first = all[0]
      const last = all[all.length - 1]
      const active = document.activeElement
      if (!dialog!.contains(active)) {
        event.preventDefault()
        first.focus()
      } else if (event.shiftKey && active === first) {
        event.preventDefault()
        last.focus()
      } else if (!event.shiftKey && active === last) {
        event.preventDefault()
        first.focus()
      }
    }
    document.addEventListener('keydown', onKeyDown)

    return () => {
      document.removeEventListener('keydown', onKeyDown)
      unlockScroll()
      // Read at close time on purpose: the opener is not owned by this component, so its ref still points at the live button.
      const returnRef = returnFocusTo
      const target = returnRef?.current ?? opener
      if (target && document.contains(target)) target.focus()
    }
  }, [returnFocusTo, closing])

  return (
    <div
      ref={backdropRef}
      className={closing ? 'modal-backdrop modal-backdrop--closing' : 'modal-backdrop'}
      inert={closing}
      // Close on a click that both started and ended on the backdrop, after the browser has moved focus,
      // so a text selection dragged out of an input never closes the dialog and focus can be restored reliably.
      onMouseDown={(event) => {
        pressedBackdrop.current = event.target === event.currentTarget
      }}
      onClick={(event) => {
        if (pressedBackdrop.current && event.target === event.currentTarget) onClose()
        pressedBackdrop.current = false
      }}
    >
      <div ref={dialogRef} role="dialog" aria-modal="true" aria-labelledby={labelledBy} className={size ? `modal modal--${size} card` : 'modal card'}>
        {children}
      </div>
    </div>
  )
}
