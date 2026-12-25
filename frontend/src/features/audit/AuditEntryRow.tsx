import { useId, useState } from 'react'
import { areaLabel } from './areas'
import type { AuditEntry } from './types'
import { formatDateTime } from '@/shared/lib/format'

const none = <span className="muted">none</span>
const value = (text: string | null) => (text === null || text === '' ? none : text)

/** Who did it: the account's name, or "Unknown" when there is none (a failed sign-in also shows the username that was tried). */
function person(entry: AuditEntry): string {
  if (entry.actorName) return entry.actorName
  return entry.username ? `Unknown ("${entry.username}")` : 'Unknown'
}

/**
 * One audit entry: a row of the log table. An entry with changes or sign-in details gets an ellipsis (details) toggle that opens a
 * row under it (an accordion); any other entry is plain. Each entry is its own tbody so the opened row stays with it.
 * The roles restate the table semantics: on a phone the CSS turns the table into blocks, which would otherwise drop them.
 */
export function AuditEntryRow({ entry }: { entry: AuditEntry }) {
  const [open, setOpen] = useState(false)
  const panelId = useId()
  const hasSignIn = entry.username !== null || entry.ipAddress !== null
  const expandable = entry.changes.length > 0 || hasSignIn

  return (
    <tbody role="rowgroup" className="audit-entry" data-open={expandable && open ? 'true' : undefined}>
      <tr role="row" className="audit-entry__row">
        <td role="cell" className="audit-entry__when" data-label="Audited On">
          <time dateTime={entry.at}>{formatDateTime(entry.at)}</time>
        </td>
        <td role="cell" className="audit-entry__area" data-label="Area">
          <span className="badge">{areaLabel(entry.area)}</span>
        </td>
        <td role="cell" className="audit-entry__summary" data-label="Details">{entry.summary}</td>
        <td role="cell" className="audit-entry__person" data-label="By">{person(entry)}</td>
        <td role="cell" className="audit-entry__toggle">
          {expandable && (
            <button
              type="button"
              className="btn audit-toggle"
              aria-expanded={open}
              aria-controls={open ? panelId : undefined}
              aria-label={`Details for ${entry.summary}`}
              title="Show details"
              onClick={() => setOpen((previous) => !previous)}
            >
              <svg className="audit-toggle__icon" viewBox="0 0 24 24" width="20" height="20" aria-hidden="true" focusable="false">
                <circle cx="5" cy="12" r="2" fill="currentColor" />
                <circle cx="12" cy="12" r="2" fill="currentColor" />
                <circle cx="19" cy="12" r="2" fill="currentColor" />
              </svg>
            </button>
          )}
        </td>
      </tr>
      {expandable && open && (
        <tr role="row" id={panelId} className="audit-entry__details">
          <td role="cell" colSpan={5}>
            {hasSignIn && (
              <dl className="audit-facts">
                {entry.username !== null && (
                  <div>
                    <dt>Username</dt>
                    <dd>{entry.username}</dd>
                  </div>
                )}
                {entry.ipAddress !== null && (
                  <div>
                    <dt>IP address</dt>
                    <dd>{entry.ipAddress}</dd>
                  </div>
                )}
              </dl>
            )}
            {entry.changes.length > 0 && (
              <table className="audit-table" role="table" aria-label={`Changes to ${entry.summary}`}>
                <thead role="rowgroup">
                  <tr role="row">
                    <th role="columnheader" scope="col">Field</th>
                    <th role="columnheader" scope="col">Before</th>
                    <th role="columnheader" scope="col">After</th>
                  </tr>
                </thead>
                <tbody role="rowgroup">
                  {entry.changes.map((change, index) => (
                    <tr key={`${change.field}-${index}`} role="row">
                      <th role="rowheader" scope="row">{change.field}</th>
                      <td role="cell" data-label="Before">{value(change.before)}</td>
                      <td role="cell" data-label="After">{value(change.after)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            )}
          </td>
        </tr>
      )}
    </tbody>
  )
}
