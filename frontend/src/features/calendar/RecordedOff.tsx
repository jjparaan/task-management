import { useMutation } from '@tanstack/react-query'
import { useId } from 'react'
import { calendarApi } from './api'
import { dayRuns, monthLabel } from './month'
import type { Calendar } from './types'
import { formatDateOnly } from '@/shared/lib/format'
import { notify } from '@/shared/lib/notify'
import { saveFailure } from '@/shared/lib/saveFailure'

interface Props {
  calendar: Calendar
  kind: 'planned' | 'unexpected'
  busy: boolean
  onChanged: () => void
}

const rangeText = (from: string, to: string) => (from === to ? formatDateOnly(from) : `${formatDateOnly(from)} to ${formatDateOnly(to)}`)

/** What is recorded in the month on screen, in runs of days, each with a button to take it back. */
export function RecordedOff({ calendar, kind, busy, onChanged }: Props) {
  const headingId = useId()
  const isKind = (day: Calendar['days'][number], userId: string) =>
    (day.daysOff?.includes(userId) ?? false) && (day.onLeave?.includes(userId) ?? false) === (kind === 'unexpected')
  const recorded = calendar.members.flatMap((member) =>
    dayRuns(calendar.days.filter((day) => isKind(day, member.userId)).map((day) => day.date)).map((run) => ({ ...run, userId: member.userId, name: member.name })),
  )

  const remove = useMutation({
    mutationFn: (run: (typeof recorded)[number]) => calendarApi.removeDaysOff(calendar.teamId, run.userId, run.from, run.to),
    onSuccess: ({ days }, run) => {
      notify.success(
        kind === 'planned' ? `Removed ${days} ${days === 1 ? 'day' : 'days'} off for ${run.name}.` : `Removed the leave for ${run.name}. Anyone covering stays assigned.`,
      )
      onChanged()
    },
    onError: (error) => notify.error(saveFailure(error, [], 'Could not remove it. Please try again.').formMessage ?? ''),
  })

  return (
    <section className="panel" aria-labelledby={headingId}>
      <div className="panel__head">
        <h3 id={headingId}>Recorded in {monthLabel(calendar.month)}</h3>
        <span className="muted">{recorded.length}</span>
      </div>
      <div className="panel__body">
        {recorded.length === 0 ? (
          <p className="muted">None yet.</p>
        ) : (
          <ul>
            {recorded.map((run) => (
              <li key={`${run.userId}-${run.from}`} className="recorded">
                <span className="recorded__who">
                  <strong>{run.name}</strong>
                  <span className="muted">{rangeText(run.from, run.to)}</span>
                </span>
                <button
                  type="button"
                  className="btn"
                  disabled={busy || remove.isPending}
                  aria-label={`Remove ${run.name}, ${rangeText(run.from, run.to)}`}
                  onClick={() => remove.mutate(run)}
                >
                  Remove
                </button>
              </li>
            ))}
          </ul>
        )}
      </div>
    </section>
  )
}
