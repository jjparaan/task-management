import { ConfirmModal } from './ConfirmModal'
import { formatDay } from '@/shared/lib/format'

interface Props {
  title: string
  /** The server's sentence, e.g. "This removes 2 later assignments." */
  message: string
  /** The days (yyyy-MM-dd) whose assignments go. */
  dates: string[]
  /** Named after the change: "Move Ana", "Deactivate Ben". */
  action: string
  busy: boolean
  onConfirm: () => void
  onClose: () => void
}

/** Asks before a change that also removes someone's assignments, and lists the days. */
export function ConfirmAssignmentsModal({ title, message, dates, action, busy, onConfirm, onClose }: Props) {
  return (
    <ConfirmModal title={title} action={action} busy={busy} onConfirm={onConfirm} onClose={onClose}>
      <p>{message} They do not come back if you undo this later.</p>
      <ul className="date-list" aria-label="Days affected">
        {dates.map((day) => (
          <li key={day}>{formatDay(day)}</li>
        ))}
      </ul>
    </ConfirmModal>
  )
}
