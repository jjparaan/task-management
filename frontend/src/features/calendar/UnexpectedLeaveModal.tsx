import { useMutation, useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import type { FormEvent, RefObject } from 'react'
import { CALENDAR_KEY, calendarApi } from './api'
import { OffDates } from './OffDates'
import { RecordedOff } from './RecordedOff'
import type { Calendar, LeaveDay } from './types'
import { ApiError } from '@/shared/api/client'
import { Field, firstError } from '@/shared/components/Field'
import { Modal } from '@/shared/components/Modal'
import { formatDay } from '@/shared/lib/format'
import { notify } from '@/shared/lib/notify'
import { saveFailure } from '@/shared/lib/saveFailure'

interface Props {
  calendar: Calendar
  returnFocusTo: RefObject<HTMLElement | null>
  onClose: () => void
  /** Something changed: the page refreshes the month. */
  onChanged: () => void
}

const plural = (days: number) => `${days} ${days === 1 ? 'day' : 'days'} this month`

/** Someone suddenly cannot come: records it from today on, and has someone free take over each day they were assigned. */
export function UnexpectedLeaveModal({ calendar, returnFocusTo, onClose, onChanged }: Props) {
  const assignedToday = new Set(calendar.days.find((day) => day.date === calendar.today)?.people.map((person) => person.userId))
  // Whoever is on today is the likeliest one to call in.
  const members = calendar.members
    .filter((member) => member.canAssign)
    .sort((a, b) => Number(assignedToday.has(b.userId)) - Number(assignedToday.has(a.userId)))
  const [userId, setUserId] = useState('')
  const [from, setFrom] = useState(calendar.today)
  const [to, setTo] = useState(calendar.today)
  /** What was picked by hand, by person and day; until then a day has the suggestion. */
  const [picked, setPicked] = useState<Record<string, string>>({})
  const [errors, setErrors] = useState<Record<string, string[]>>({})
  const [formError, setFormError] = useState<string | null>(null)
  const name = members.find((member) => member.userId === userId)?.name ?? 'Someone'

  const cover = useQuery({
    queryKey: [...CALENDAR_KEY, calendar.teamId, 'unexpected-leave', userId, from, to],
    queryFn: () => calendarApi.leaveCover(calendar.teamId, userId, from, to),
    enabled: userId !== '',
    staleTime: 0,
  })
  const days = cover.data
  const choice = (day: LeaveDay) => {
    const mine = picked[`${userId} ${day.date}`]
    return mine === '' || day.free.some((person) => person.userId === mine) ? mine : (day.suggestedUserId ?? '')
  }

  const save = useMutation({
    mutationFn: () =>
      calendarApi.addUnexpectedLeave(calendar.teamId, { userId, from, to, covers: (days ?? []).map((day) => ({ date: day.date, userId: choice(day) || null })) }),
    onSuccess: (saved) => {
      const open = (days?.length ?? 0) - saved.covered
      if (saved.days === 0 && saved.covered === 0) notify.warning('That leave was already recorded.')
      else notify.success(`Added leave for ${name}.${open > 0 ? ` ${open} ${open === 1 ? 'day has' : 'days have'} no replacement.` : ''}`)
      onChanged()
      onClose()
    },
    onError: (error) => {
      const { fieldErrors, formMessage } = saveFailure(error, ['userId', 'from', 'to'], 'Could not add the leave. Please try again.')
      setErrors(fieldErrors)
      setFormError(formMessage)
      // The schedule changed: offer who is free now.
      if (error instanceof ApiError && error.status === 409) void cover.refetch()
    },
  })

  function onSubmit(event: FormEvent) {
    event.preventDefault()
    setFormError(null)
    if (!userId) return setErrors({ userId: ['Choose a member.'] })
    setErrors({})
    save.mutate()
  }

  return (
    <Modal size="wide" labelledBy="leave-heading" returnFocusTo={returnFocusTo} onClose={() => !save.isPending && onClose()}>
      <form className="stack modal-fill" onSubmit={onSubmit} noValidate>
        <div>
          <h2 id="leave-heading">Add unexpected leave</h2>
          <p className="muted">For someone who suddenly can’t come. Choose who covers their days.</p>
        </div>
        {formError && (
          <div role="alert" className="alert alert--error">
            {formError}
          </div>
        )}
        <div className="modal-columns">
          <div className="modal-columns__main">
            <Field id="leave-user" label="Member" error={firstError(errors, 'userId')}>
              <select id="leave-user" value={userId} onChange={(event) => setUserId(event.target.value)}>
                <option value="" disabled>
                  Choose a member
                </option>
                {members.map((member) => (
                  <option key={member.userId} value={member.userId}>
                    {assignedToday.has(member.userId) ? `${member.name} (assigned today)` : member.name}
                  </option>
                ))}
              </select>
            </Field>
            <OffDates
              id="leave"
              from={from}
              to={to}
              onChange={(first, last) => {
                setFrom(first)
                setTo(last)
              }}
              errors={errors}
              min={calendar.today}
              max={calendar.lastDay}
              today={calendar.today}
            />
            <section className="panel" aria-labelledby="cover-heading">
              <div className="panel__head">
                <h3 id="cover-heading">Who covers</h3>
                {days && days.length > 0 && <span className="muted">{days.length === 1 ? '1 day' : `${days.length} days`}</span>}
              </div>
              <div className="panel__body" aria-live="polite">
                {!userId ? (
                  <p className="muted">Choose a member first.</p>
                ) : cover.isError ? (
                  <p className="field-error">{saveFailure(cover.error, [], 'Could not check who is free. Please try again.').formMessage}</p>
                ) : !days ? (
                  <p className="muted">Checking who is free…</p>
                ) : days.length === 0 ? (
                  <p className="muted">{name} is not assigned then, so nobody has to cover.</p>
                ) : (
                  <ul>
                    {days.map((day) => (
                      <li key={day.date} className="cover field">
                        <label htmlFor={`cover-${day.date}`}>{formatDay(day.date)}</label>
                        <select
                          id={`cover-${day.date}`}
                          value={choice(day)}
                          onChange={(event) => setPicked({ ...picked, [`${userId} ${day.date}`]: event.target.value })}
                        >
                          <option value="">{day.free.length === 0 ? 'Nobody is free' : 'No replacement'}</option>
                          {day.free.map((person) => (
                            <option key={person.userId} value={person.userId}>
                              {person.name}, {plural(person.days)}
                            </option>
                          ))}
                        </select>
                      </li>
                    ))}
                  </ul>
                )}
              </div>
            </section>
          </div>
          <RecordedOff calendar={calendar} kind="unexpected" busy={save.isPending} onChanged={onChanged} />
        </div>
        <div className="row row--actions">
          <button type="button" className="btn" onClick={onClose} disabled={save.isPending}>
            Cancel
          </button>
          <button type="submit" className="btn btn-primary" disabled={save.isPending || (userId !== '' && (!days || cover.isFetching))}>
            Add leave
          </button>
        </div>
      </form>
    </Modal>
  )
}
