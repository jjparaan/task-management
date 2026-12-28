import { useMutation } from '@tanstack/react-query'
import { useId, useState } from 'react'
import { calendarApi } from './api'
import { dayRuns, monthLabel } from '@/shared/lib/month'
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

const dayCount = (days: number) => `${days} ${days === 1 ? 'day' : 'days'}`
const rangeText = (from: string, to: string) => (from === to ? formatDateOnly(from) : `${formatDateOnly(from)} to ${formatDateOnly(to)}`)

/** What is recorded in the month on screen, in runs of days. A single day is taken back at once; of a longer run, the days are chosen first. */
export function RecordedOff({ calendar, kind, busy, onChanged }: Props) {
  const headingId = useId()
  const isKind = (day: Calendar['days'][number], userId: string) =>
    (day.daysOff?.includes(userId) ?? false) && (day.onLeave?.includes(userId) ?? false) === (kind === 'unexpected')
  const recorded = calendar.members.flatMap((member) =>
    dayRuns(calendar.days.filter((day) => isKind(day, member.userId)).map((day) => day.date)).map((run) => ({
      ...run,
      userId: member.userId,
      name: member.name,
      days: calendar.days.map((day) => day.date).filter((date) => date >= run.from && date <= run.to),
    })),
  )
  const [choosing, setChoosing] = useState<{ key: string; ticked: Set<string> } | null>(null)

  const remove = useMutation({
    mutationFn: ({ userId, dates }: { userId: string; name: string; dates: string[] }) => calendarApi.removeDaysOff(calendar.teamId, userId, dates),
    onSuccess: ({ days }, { name }) => {
      setChoosing(null)
      notify.success(`Removed ${dayCount(days)} ${kind === 'planned' ? 'off' : 'of leave'} for ${name}.${kind === 'planned' ? '' : ' Anyone covering stays assigned.'}`)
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
            {recorded.map((run) => {
              const key = `${run.userId}-${run.from}`
              const text = rangeText(run.from, run.to)
              const chosen = choosing?.key === key ? choosing.ticked : null
              const waiting = busy || remove.isPending
              const tick = (dates: string[], on: boolean) => {
                const ticked = new Set(chosen)
                for (const date of dates) if (on) ticked.add(date); else ticked.delete(date)
                setChoosing({ key, ticked })
              }
              return (
                <li key={key} className="recorded">
                  <div className="recorded__row">
                    <span className="recorded__who">
                      <strong>{run.name}</strong>
                      <span className="muted">{text}</span>
                    </span>
                    <button
                      type="button"
                      className="btn"
                      disabled={waiting}
                      aria-expanded={run.days.length > 1 ? chosen !== null : undefined}
                      aria-label={chosen ? `Keep ${run.name}, ${text}` : `Remove ${run.name}, ${text}`}
                      onClick={() => {
                        if (run.days.length === 1) remove.mutate({ userId: run.userId, name: run.name, dates: run.days })
                        else setChoosing(chosen ? null : { key, ticked: new Set() })
                      }}
                    >
                      {chosen ? 'Keep' : 'Remove'}
                    </button>
                  </div>
                  {chosen && (
                    <fieldset className="recorded__days">
                      <legend>Which days to remove?</legend>
                      <label>
                        <input type="checkbox" checked={chosen.size === run.days.length} disabled={waiting} onChange={(event) => tick(run.days, event.target.checked)} />
                        All {run.days.length} days
                      </label>
                      {run.days.map((date) => (
                        <label key={date}>
                          <input type="checkbox" checked={chosen.has(date)} disabled={waiting} onChange={(event) => tick([date], event.target.checked)} />
                          {formatDateOnly(date)}
                        </label>
                      ))}
                      <button
                        type="button"
                        className="btn btn-danger btn-block"
                        disabled={waiting || chosen.size === 0}
                        onClick={() => remove.mutate({ userId: run.userId, name: run.name, dates: run.days.filter((date) => chosen.has(date)) })}
                      >
                        {chosen.size === 0 ? 'Choose the days' : `Remove ${dayCount(chosen.size)}`}
                      </button>
                    </fieldset>
                  )}
                </li>
              )
            })}
          </ul>
        )}
      </div>
    </section>
  )
}
