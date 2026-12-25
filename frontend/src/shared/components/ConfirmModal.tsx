import { useId } from 'react'
import type { ReactNode, RefObject } from 'react'
import { Modal } from './Modal'

interface Props {
  title: string
  /** What will happen. */
  children: ReactNode
  /** The button says what it does: "Archive team", never "OK". */
  action: string
  cancel?: string
  danger?: boolean
  busy?: boolean
  /** There is nothing to do: only Cancel works. */
  disabled?: boolean
  error?: string | null
  returnFocusTo?: RefObject<HTMLElement | null>
  onConfirm: () => void
  onClose: () => void
}

/** Asks before something that is hard to undo. */
export function ConfirmModal({ title, children, action, cancel = 'Cancel', danger = true, busy = false, disabled = false, error, returnFocusTo, onConfirm, onClose }: Props) {
  const headingId = useId()
  return (
    <Modal labelledBy={headingId} returnFocusTo={returnFocusTo} onClose={() => !busy && onClose()}>
      <div className="stack">
        <h2 id={headingId}>{title}</h2>
        {error && (
          <div role="alert" className="alert alert--error">
            {error}
          </div>
        )}
        {children}
        <div className="row row--actions">
          <button type="button" className="btn" onClick={onClose} disabled={busy}>
            {cancel}
          </button>
          <button type="button" className={danger ? 'btn btn-danger' : 'btn btn-primary'} onClick={onConfirm} disabled={busy || disabled}>
            {action}
          </button>
        </div>
      </div>
    </Modal>
  )
}
