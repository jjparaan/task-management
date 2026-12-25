import { useMutation } from '@tanstack/react-query'
import { useState } from 'react'
import type { FormEvent, RefObject } from 'react'
import { holidaysApi } from './api'
import type { Holiday } from './types'
import { DatePicker } from '@/shared/components/DatePicker'
import { Field, firstError } from '@/shared/components/Field'
import { Modal } from '@/shared/components/Modal'
import { todayInManila } from '@/shared/lib/format'
import { saveFailure } from '@/shared/lib/saveFailure'

interface Props {
  /** The holiday to edit, or null to add one. */
  holiday: Holiday | null
  /** The year the page shows; the date is chosen in it. */
  year: number
  returnFocusTo: RefObject<HTMLElement | null>
  onClose: () => void
  onSaved: () => void
}

export function HolidayModal({ holiday, year, returnFocusTo, onClose, onSaved }: Props) {
  const [name, setName] = useState(holiday?.name ?? '')
  const [date, setDate] = useState(holiday?.date ?? '')
  const [errors, setErrors] = useState<Record<string, string[]>>({})
  const [formError, setFormError] = useState<string | null>(null)

  const save = useMutation({
    mutationFn: () => holidaysApi.save(holiday?.id ?? null, { date, name: name.trim() }),
    onSuccess: onSaved,
    onError: (error) => {
      const { fieldErrors, formMessage } = saveFailure(error, ['date', 'name'], 'Could not save the holiday. Please try again.')
      setErrors(fieldErrors)
      setFormError(formMessage)
    },
  })

  function onSubmit(event: FormEvent) {
    event.preventDefault()
    setErrors({})
    setFormError(null)
    save.mutate()
  }

  const dateError = firstError(errors, 'date')
  return (
    <Modal labelledBy="holiday-heading" returnFocusTo={returnFocusTo} onClose={() => !save.isPending && onClose()}>
      <form className="stack" onSubmit={onSubmit} noValidate>
        <h2 id="holiday-heading">{holiday ? `Edit ${holiday.name}` : `Add a holiday in ${year}`}</h2>
        {formError && (
          <div role="alert" className="alert alert--error">
            {formError}
          </div>
        )}
        <Field id="holidayName" label="Name" error={firstError(errors, 'name')}>
          <input id="holidayName" autoComplete="off" value={name} onChange={(event) => setName(event.target.value)} />
        </Field>
        <div className="field">
          <label id="holidayDate-label" htmlFor="holidayDate">
            Date
          </label>
          <DatePicker
            id="holidayDate"
            labelId="holidayDate-label"
            value={date}
            min={`${year}-01-01`}
            max={`${year}-12-31`}
            today={todayInManila()}
            onChange={setDate}
          />
          {dateError && (
            <span className="field-error" role="alert">
              {dateError}
            </span>
          )}
        </div>
        <div className="row row--actions">
          <button type="button" className="btn" onClick={onClose} disabled={save.isPending}>
            Cancel
          </button>
          <button type="submit" className="btn btn-primary" disabled={save.isPending}>
            {holiday ? 'Save' : 'Add holiday'}
          </button>
        </div>
      </form>
    </Modal>
  )
}
