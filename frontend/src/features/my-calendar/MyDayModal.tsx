import type { RefObject } from 'react'
import { EntryLine, SchedulerMarks } from './MyDayContent'
import type { EntryKind, MyDay, MyEntry } from './types'
import { Modal } from '@/shared/components/Modal'
import { formatDay } from '@/shared/lib/format'

interface Props {
  day: MyDay
  entries: MyEntry[]
  today: string
  returnFocusTo: RefObject<HTMLElement | null>
  onOpenEntry: (entry: MyEntry) => void
  onAdd: (kind: EntryKind, date: string) => void
  onClose: () => void
}

/** Everything on one day, with nothing cut short. */
export function MyDayModal({ day, entries, today, returnFocusTo, onOpenEntry, onAdd, onClose }: Props) {
  const nothing = !day.holiday && !day.teamName && !day.dayOff && entries.length === 0
  return (
    <Modal labelledBy="my-day-heading" returnFocusTo={returnFocusTo} onClose={onClose}>
      <div className="stack">
        <h2 id="my-day-heading">{formatDay(day.date)}</h2>
        {day.holiday && <p className="cal-holiday">{day.holiday}</p>}
        {nothing && <p className="muted">Nothing on this day yet.</p>}
        <ul className="my-day">
          <SchedulerMarks day={day} />
          {entries.map((entry) => (
            <li key={entry.id}>
              <button type="button" className={`my-entry my-entry--${entry.kind.toLowerCase()}`} onClick={() => onOpenEntry(entry)}>
                <EntryLine entry={entry} />
                {entry.details && <span className="my-entry__details">{entry.details}</span>}
              </button>
            </li>
          ))}
        </ul>
        <div className="row row--actions">
          <button type="button" className="btn" onClick={onClose}>
            Close
          </button>
          <button type="button" className="btn" onClick={() => onAdd('Note', day.date)}>
            Add note
          </button>
          {day.date >= today && (
            <button type="button" className="btn btn-primary" onClick={() => onAdd('Reminder', day.date)}>
              Add reminder
            </button>
          )}
        </div>
      </div>
    </Modal>
  )
}
