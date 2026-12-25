import { useMutation } from '@tanstack/react-query'
import { useState } from 'react'
import type { FormEvent, RefObject } from 'react'
import { calendarApi } from './api'
import { OffDates } from './OffDates'
import { RecordedOff } from './RecordedOff'
import type { Calendar } from './types'
import { ApiError } from '@/shared/api/client'
import { ConfirmAssignmentsModal } from '@/shared/components/ConfirmAssignmentsModal'
import { Field, firstError } from '@/shared/components/Field'
import { Modal } from '@/shared/components/Modal'
import { notify } from '@/shared/lib/notify'
import { saveFailure } from '@/shared/lib/saveFailure'

interface Props {
  calendar: Calendar
  returnFocusTo: RefObject<HTMLElement | null>
  onClose: () => void
  /** Something changed: the page refreshes the month. */
  onChanged: () => void
}

/** Records planned days a member cannot be assigned, and lists this month's so one can be taken back. */
export function DaysOffModal({ calendar, returnFocusTo, onClose, onChanged }: Props) {
  const members = calendar.members.filter((member) => member.canAssign)
  const [userId, setUserId] = useState('')
  const [from, setFrom] = useState('')
  const [to, setTo] = useState('')
  const [errors, setErrors] = useState<Record<string, string[]>>({})
  const [formError, setFormError] = useState<string | null>(null)
  const [question, setQuestion] = useState<ApiError | null>(null)
  const name = members.find((member) => member.userId === userId)?.name ?? 'Someone'

  const add = useMutation({
    mutationFn: (confirm: boolean) => calendarApi.addDaysOff(calendar.teamId, { userId, from, to, confirm }),
    onSuccess: ({ days }) => {
      if (days === 0) notify.warning('Those days off were already recorded.')
      else notify.success(`Added ${days} ${days === 1 ? 'day' : 'days'} off for ${name}.`)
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

  if (question) {
    return (
      <ConfirmAssignmentsModal
        title={`${name} is already assigned`}
        message={question.message}
        dates={question.confirmDates ?? []}
        action="Add days off"
        busy={add.isPending}
        onConfirm={() => add.mutate(true)}
        onClose={() => setQuestion(null)}
      />
    )
  }

  function onSubmit(event: FormEvent) {
    event.preventDefault()
    setErrors({})
    setFormError(null)
    add.mutate(false)
  }

  return (
    <Modal size="wide" labelledBy="off-heading" returnFocusTo={returnFocusTo} onClose={() => !add.isPending && onClose()}>
      <form className="stack modal-fill" onSubmit={onSubmit} noValidate>
        <div>
          <h2 id="off-heading">Add days off</h2>
          <p className="muted">For leave you know about beforehand. Auto-assign skips these days.</p>
        </div>
        {formError && (
          <div role="alert" className="alert alert--error">
            {formError}
          </div>
        )}
        <div className="modal-columns">
          <div className="modal-columns__main">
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
            <OffDates
              id="off"
              from={from}
              to={to}
              onChange={(first, last) => {
                setFrom(first)
                setTo(last)
              }}
              errors={errors}
              max={calendar.lastDay}
              today={calendar.today}
              openOn={calendar.today.startsWith(calendar.month) ? calendar.today : `${calendar.month}-01`}
            />
          </div>
          <RecordedOff calendar={calendar} kind="planned" busy={add.isPending} onChanged={onChanged} />
        </div>
        <div className="row row--actions">
          <button type="button" className="btn" onClick={onClose} disabled={add.isPending}>
            Cancel
          </button>
          <button type="submit" className="btn btn-primary" disabled={add.isPending}>
            Add days off
          </button>
        </div>
      </form>
    </Modal>
  )
}
