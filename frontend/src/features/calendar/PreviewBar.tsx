import { useEffect, useRef } from 'react'
import { monthLabel } from '@/shared/lib/month'
import type { Draft, MoveLine } from './moves'
import type { Plan } from './types'
import { formatDateOnly } from '@/shared/lib/format'

interface Props {
  month: string
  /** What auto-assign worked out; null when names were only moved by hand. */
  plan: Plan | null
  /** That plan with the moves made on it. */
  draft: Draft
  /** Names can be dragged here (not on a phone). */
  canMove: boolean
  /** Why a save was refused; the plan shown is then already the new one. */
  message: string | null
  busy: boolean
  onSave: () => void
  onUndo: () => void
  /** The reason for one of the moves (by its `index`) was typed. */
  onReason: (index: number, reason: string) => void
  onDiscard: () => void
}

const names = (count: number) => `${count} ${count === 1 ? 'name' : 'names'} moved`
const people = (count: number) => `${count} ${count === 1 ? 'assignment' : 'assignments'}`

function summary(plan: Plan | null, moved: number): string {
  const nothingPlanned = !plan || plan.added.length + plan.removed.length === 0
  if (nothingPlanned && moved > 0) return `${names(moved)}. Nothing is saved yet.`
  const { added, removed, shortDays } = plan!
  if (added.length === 0 && removed.length === 0)
    return shortDays.length === 0 ? 'Every day is already filled. There is nothing to add.' : 'Nobody else is free on the days that are short.'
  const parts = [added.length > 0 && `adds ${people(added.length)}`, removed.length > 0 && `removes ${people(removed.length)}`].filter(Boolean)
  return `This plan ${parts.join(' and ')}${moved > 0 ? `, with ${names(moved)} by hand` : ''}. Nothing is saved yet.`
}

const lineText = ({ name, from, to, swapName }: MoveLine) =>
  swapName ? `${name} (${formatDateOnly(from)}) and ${swapName} (${formatDateOnly(to)}) swapped` : `${name}: ${formatDateOnly(from)} to ${formatDateOnly(to)}`

/** Stays above the calendar while a plan, or names moved by hand, are not saved yet. */
export function PreviewBar({ month, plan, draft, canMove, message, busy, onSave, onUndo, onReason, onDiscard }: Props) {
  const heading = useRef<HTMLHeadingElement>(null)
  const planned = plan !== null
  // Only for a plan, which comes out of a window that has closed. A dropped name must not scroll the page away.
  useEffect(() => {
    if (planned) heading.current?.focus()
  }, [planned])
  const nothing = draft.moved === 0 && (!plan || plan.added.length + plan.removed.length === 0)

  return (
    <section
      className="card stack preview-bar"
      aria-labelledby="preview-heading"
      // A name let go over a reason would otherwise be typed into it.
      onDragOver={(event) => {
        event.preventDefault()
        event.dataTransfer.dropEffect = 'none'
      }}
      onDrop={(event) => event.preventDefault()}
    >
      <div className="row row--between">
        <div>
          <h2 id="preview-heading" ref={heading} tabIndex={-1}>
            {planned ? 'Plan for' : 'Changes to'} {monthLabel(month)}
          </h2>
          <p>{summary(plan, draft.moved)}</p>
          {canMove && planned && !nothing && <p className="muted">You can still drag names to other days, or onto each other to swap them.</p>}
        </div>
        <div className="row">
          {draft.moved > 0 && (
            <button type="button" className="btn" onClick={onUndo} disabled={busy}>
              Undo last move
            </button>
          )}
          <button type="button" className="btn" onClick={onDiscard} disabled={busy}>
            {nothing ? 'Close' : 'Discard'}
          </button>
          {!nothing && (
            <button type="button" className="btn btn-primary" onClick={onSave} disabled={busy}>
              Save plan
            </button>
          )}
        </div>
      </div>
      {message && (
        <div role="alert" className="alert alert--info">
          {message}
        </div>
      )}
      <div className="preview-bar__columns">
        {draft.lines.length > 0 && (
          <fieldset className="move-reasons">
            <legend>
              Why? <span className="muted">Optional. Kept as a note on both days.</span>
            </legend>
            <ul>
              {/* The latest on top, so the one just dropped is always in view. */}
              {[...draft.lines].reverse().map((line) => (
                <li key={line.index}>
                  <label htmlFor={`reason-${line.index}`}>{lineText(line)}</label>
                  <input
                    id={`reason-${line.index}`}
                    type="text"
                    placeholder="Reason"
                    maxLength={200}
                    autoComplete="off"
                    value={line.reason ?? ''}
                    disabled={busy}
                    onChange={(event) => onReason(line.index, event.target.value)}
                  />
                </li>
              ))}
            </ul>
          </fieldset>
        )}
        <div className="stack">
          {draft.warnings.length > 0 && (
            <div role="status" className="alert alert--info">
              <p>
                <strong>Check these before you save:</strong>
              </p>
              <ul className="preview-bar__warnings">
                {draft.warnings.map((warning) => (
                  <li key={warning}>{warning}</li>
                ))}
              </ul>
            </div>
          )}
          {draft.unfilled.length > 0 && (
            <div>
              <p>
                <strong>
                  Short on {draft.unfilled.length} {draft.unfilled.length === 1 ? 'day' : 'days'}
                </strong>{' '}
                (not enough people are free):
              </p>
              <ul className="date-list" aria-label="Short days">
                {draft.unfilled.map((day) => (
                  <li key={day.date}>
                    {formatDateOnly(day.date)}: {day.assigned} of {day.needed}
                  </li>
                ))}
              </ul>
            </div>
          )}
        </div>
      </div>
    </section>
  )
}
