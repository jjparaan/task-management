import { useEffect, useRef } from 'react'
import type { ReactNode, RefObject } from 'react'
import { lockBodyScroll } from '@/shared/lib/scrollLock'

const focusable = 'a[href], button:not([disabled]), input:not([disabled]), select:not([disabled]), textarea:not([disabled]), [tabindex]:not([tabindex="-1"])'

interface ModalProps {
  /** id of the heading inside `children` that names the dialog. */
  labelledBy: string
  onClose: () => void
  /** Where focus goes when the dialog closes (the control that opened it). Defaults to whatever had focus before it opened. */
  returnFocusTo?: RefObject<HTMLElement | null>
  children: ReactNode
}

/**
 * An accessible modal dialog: focus moves in when it opens, Tab stays inside, Escape or a click on the backdrop closes it,
 * and focus goes back to the opener afterwards. Render it next to (not inside) any form that opened it.
 */
export function Modal({ labelledBy, onClose, returnFocusTo, children }: ModalProps) {
  const dialogRef = useRef<HTMLDivElement>(null)
  const pressedBackdrop = useRef(false)
  // Always call the latest onClose without re-running the focus effect on every render.
  const onCloseRef = useRef(onClose)
  useEffect(() => {
    onCloseRef.current = onClose
  })

  useEffect(() => {
    const dialog = dialogRef.current
    if (!dialog) return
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
  }, [returnFocusTo])

  return (
    <div
      className="modal-backdrop"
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
      <div ref={dialogRef} role="dialog" aria-modal="true" aria-labelledby={labelledBy} className="modal card">
        {children}
      </div>
    </div>
  )
}
