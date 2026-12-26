import { noteText } from './notes'
import type { MoveNote } from './types'
import { formatDateTime } from '@/shared/lib/format'

/** Why names were moved to or from a day, for looking back. */
export function DayNotes({ notes, date }: { notes: MoveNote[]; date: string }) {
  return (
    <section className="panel" aria-labelledby="day-notes-heading">
      <div className="panel__head">
        <h3 id="day-notes-heading">Notes</h3>
        <span className="muted">{notes.length}</span>
      </div>
      <div className="panel__body">
        <ul>
          {notes.map((note) => (
            <li key={note.id} className="day-note">
              <p>{noteText(note, date)}</p>
              {note.reason ? <p className="day-note__reason">{note.reason}</p> : <p className="muted">No reason given.</p>}
              <p className="muted day-note__by">
                {note.by}, {formatDateTime(note.at)}
              </p>
            </li>
          ))}
        </ul>
      </div>
    </section>
  )
}
