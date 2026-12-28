import { useMutation } from '@tanstack/react-query'
import type { RefObject } from 'react'
import { myCalendarApi } from './api'
import { repeatLabels } from './entries'
import type { MyEntry } from './types'
import { Modal } from '@/shared/components/Modal'
import { formatDateOnly, formatDay } from '@/shared/lib/format'
import { saveFailure } from '@/shared/lib/saveFailure'

interface Props {
  entry: MyEntry
  returnFocusTo: RefObject<HTMLElement | null>
  onClose: () => void
  onDeleted: (message: string) => void
}

/** Asks first; for a reminder that repeats, also whether one date goes or all of them. */
export function DeleteEntryModal({ entry, returnFocusTo, onClose, onDeleted }: Props) {
  const name = entry.kind.toLowerCase()
  const repeats = entry.repeat !== 'None'
  const remove = useMutation({
    mutationFn: (date: string | undefined) => myCalendarApi.remove(entry.id, date),
    onSuccess: (_, date) => onDeleted(date ? `Reminder on ${formatDateOnly(date)} deleted.` : `${entry.kind} deleted.`),
  })
  return (
    <Modal labelledBy="delete-entry-heading" returnFocusTo={returnFocusTo} onClose={() => !remove.isPending && onClose()}>
      <div className="stack">
        <h2 id="delete-entry-heading">Delete this {name}?</h2>
        {remove.isError && (
          <div role="alert" className="alert alert--error">
            {saveFailure(remove.error, [], `Could not delete the ${name}. Please try again.`).formMessage}
          </div>
        )}
        <p className="my-delete__what">
          <strong>{entry.title}</strong>, {formatDay(entry.date)}
        </p>
        {repeats && <p>It repeats {repeatLabels[entry.repeat].toLowerCase()}. Delete only this date, or all of them?</p>}
        <div className="row row--actions">
          <button type="button" className="btn" onClick={onClose} disabled={remove.isPending}>
            Cancel
          </button>
          {repeats && (
            <button type="button" className="btn btn-danger" onClick={() => remove.mutate(entry.date)} disabled={remove.isPending}>
              Only {formatDateOnly(entry.date)}
            </button>
          )}
          <button type="button" className="btn btn-danger" onClick={() => remove.mutate(undefined)} disabled={remove.isPending}>
            {repeats ? 'All dates' : `Delete ${name}`}
          </button>
        </div>
      </div>
    </Modal>
  )
}
