import { useEffect, useRef } from 'react'
import { monthLabel } from './month'
import type { Plan } from './types'
import { formatDateOnly } from '@/shared/lib/format'

interface Props {
  month: string
  plan: Plan
  /** Why a save was refused; the plan shown is then already the new one. */
  message: string | null
  busy: boolean
  onSave: () => void
  onDiscard: () => void
}

const people = (count: number) => `${count} ${count === 1 ? 'assignment' : 'assignments'}`

function summary({ added, removed, shortDays }: Plan): string {
  if (added.length === 0 && removed.length === 0)
    return shortDays.length === 0 ? 'Every day is already filled. There is nothing to add.' : 'Nobody else is free on the days that are short.'
  const parts = [added.length > 0 && `adds ${people(added.length)}`, removed.length > 0 && `removes ${people(removed.length)}`].filter(Boolean)
  return `This plan ${parts.join(' and ')}. Nothing is saved yet.`
}

/** Stays above the calendar while a plan is previewed on it. */
export function PreviewBar({ month, plan, message, busy, onSave, onDiscard }: Props) {
  const heading = useRef<HTMLHeadingElement>(null)
  useEffect(() => heading.current?.focus(), [])
  const nothing = plan.added.length === 0 && plan.removed.length === 0

  return (
    <section className="card stack preview-bar" aria-labelledby="preview-heading">
      <div className="row row--between">
        <div>
          <h2 id="preview-heading" ref={heading} tabIndex={-1}>
            Plan for {monthLabel(month)}
          </h2>
          <p>{summary(plan)}</p>
        </div>
        <div className="row">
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
      {plan.shortDays.length > 0 && (
        <div>
          <p>
            <strong>
              Short on {plan.shortDays.length} {plan.shortDays.length === 1 ? 'day' : 'days'}
            </strong>{' '}
            (not enough people are free):
          </p>
          <ul className="date-list" aria-label="Short days">
            {plan.shortDays.map((day) => (
              <li key={day.date}>
                {formatDateOnly(day.date)}: {day.assigned} of {day.needed}
              </li>
            ))}
          </ul>
        </div>
      )}
    </section>
  )
}
