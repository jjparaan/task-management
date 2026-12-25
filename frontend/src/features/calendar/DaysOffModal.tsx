import { useMutation } from '@tanstack/react-query'
import { useState } from 'react'
import type { FormEvent, RefObject } from 'react'
import { calendarApi } from './api'
import { dayRuns, monthLabel } from './month'
import type { Calendar } from './types'
import { ApiError } from '@/shared/api/client'
import { ConfirmAssignmentsModal } from '@/shared/components/ConfirmAssignmentsModal'
import { DatePicker } from '@/shared/components/DatePicker'
import { Field, firstError } from '@/shared/components/Field'
import { Modal } from '@/shared/components/Modal'
import { formatDateOnly } from '@/shared/lib/format'
import { notify } from '@/shared/lib/notify'
import { saveFailure } from '@/shared/lib/saveFailure'

interface Props {
  calendar: Calendar
  returnFocusTo: RefObject<HTMLElement | null>
  onClose: () => void
  /** Something changed: the page refreshes the month. */
  onChanged: () => void
}

const rangeText = (from: string, to: string) => (from === to ? formatDateOnly(from) : `${formatDateOnly(from)} to ${formatDateOnly(to)}`)
const count = (days: number) => `${days} ${days === 1 ? 'day' : 'days'} off`

/** Records days a member cannot be assigned, and lists this month's so one can be taken back. */
export function DaysOffModal({ calendar, returnFocusTo, onClose, onChanged }: Props) {
  const members = calendar.members.filter((member) => member.canAssign)
  const [userId, setUserId] = useState('')
  const [from, setFrom] = useState('')
  const [to, setTo] = useState('')
  const [errors, setErrors] = useState<Record<string, string[]>>({})
  const [formError, setFormError] = useState<string | null>(null)
  const [question, setQuestion] = useState<ApiError | null>(null)
  const nameOf = (id: string) => calendar.members.find((member) => member.userId === id)?.name ?? 'Someone'

  const add = useMutation({
    mutationFn: (confirm: boolean) => calendarApi.addDaysOff(calendar.teamId, { userId, from, to, confirm }),
    onSuccess: ({ days }) => {
      if (days === 0) notify.warning('Those days off were already recorded.')
      else notify.success(`Added ${count(days)} for ${nameOf(userId)}.`)
      onChanged()
      onClose()
    },
    onError: (error) => {
      if (error instanceof ApiError && error.confirmDates) return setQuestion(error)
      setQuestion(null)
      const { fieldErrors, formMessage } = saveFailure(error, ['userId', 'from', 'to'], 'Could not add the days off. Please try again.')
      setErrors(fieldErrors)
      setFormError(formMessage)
    },
  })

  const remove = useMutation({
    mutationFn: (run: { userId: string; from: string; to: string }) => calendarApi.removeDaysOff(calendar.teamId, run.userId, run.from, run.to),
    onSuccess: ({ days }, run) => {
      notify.success(`Removed ${count(days)} for ${nameOf(run.userId)}.`)
      onChanged()
    },
    onError: (error) => setFormError(saveFailure(error, [], 'Could not remove the days off. Please try again.').formMessage),
  })
  const busy = add.isPending || remove.isPending

  if (question) {
    return (
      <ConfirmAssignmentsModal
        title={`${nameOf(userId)} is already assigned`}
        message={question.message}
        dates={question.confirmDates ?? []}
        action="Add days off"
        busy={add.isPending}
        onConfirm={() => add.mutate(true)}
        onClose={() => setQuestion(null)}
      />
    )
  }

  const recorded = members.flatMap((member) =>
    dayRuns(calendar.days.filter((day) => day.daysOff?.includes(member.userId)).map((day) => day.date)).map((run) => ({ ...run, userId: member.userId, name: member.name })),
  )

  function onSubmit(event: FormEvent) {
    event.preventDefault()
    setErrors({})
    setFormError(null)
    add.mutate(false)
  }

  const dateField = (key: 'from' | 'to', label: string, value: string, onChange: (day: string) => void, min?: string) => {
    const error = firstError(errors, key)
    return (
      <div className="field">
        <label id={`off-${key}-label`} htmlFor={`off-${key}`}>
          {label}
        </label>
        <DatePicker
          id={`off-${key}`}
          labelId={`off-${key}-label`}
          value={value}
          min={min}
          max={calendar.lastDay}
          today={calendar.today}
          openOn={from || (calendar.today.startsWith(calendar.month) ? calendar.today : `${calendar.month}-01`)}
          onChange={onChange}
        />
        {error && (
          <span className="field-error" role="alert">
            {error}
          </span>
        )}
      </div>
    )
  }

  return (
    <Modal labelledBy="off-heading" returnFocusTo={returnFocusTo} onClose={() => !busy && onClose()}>
      <div className="stack">
        <form className="stack" onSubmit={onSubmit} noValidate>
          <h2 id="off-heading">Add days off</h2>
          {formError && (
            <div role="alert" className="alert alert--error">
              {formError}
            </div>
          )}
          <Field id="off-user" label="Member" error={firstError(errors, 'userId')}>
            <select id="off-user" value={userId} onChange={(event) => setUserId(event.target.value)}>
              <option value="" disabled>
                Choose a member
              </option>
              {members.map((member) => (
                <option key={member.userId} value={member.userId}>
                  {member.name}
                </option>
              ))}
            </select>
          </Field>
          <div className="form-grid form-grid--2">
            {dateField('from', 'From', from, (day) => {
              setFrom(day)
              if (to && to < day) setTo('')
            })}
            {dateField('to', 'To (blank for one day)', to, setTo, from || undefined)}
          </div>
          <div className="row row--actions">
            <button type="button" className="btn" onClick={onClose} disabled={busy}>
              Cancel
            </button>
            <button type="submit" className="btn btn-primary" disabled={busy}>
              Add days off
            </button>
          </div>
        </form>

        <section className="cal-recorded stack" aria-labelledby="recorded-heading">
          <h3 id="recorded-heading">Recorded in {monthLabel(calendar.month)}</h3>
          {recorded.length === 0 ? (
            <p className="muted">None.</p>
          ) : (
            <ul className="people__list">
              {recorded.map((run) => (
                <li key={`${run.userId}-${run.from}`} className="people__row">
                  <span className="people__name">{run.name}</span>
                  <span className="people__note">{rangeText(run.from, run.to)}</span>
                  <button type="button" className="btn" disabled={busy} aria-label={`Remove ${run.name}, ${rangeText(run.from, run.to)}`} onClick={() => remove.mutate(run)}>
                    Remove
                  </button>
                </li>
              ))}
            </ul>
          )}
        </section>
      </div>
    </Modal>
  )
}
