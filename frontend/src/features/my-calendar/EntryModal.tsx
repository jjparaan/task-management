import { useMutation } from '@tanstack/react-query'
import { useState } from 'react'
import type { FormEvent, RefObject } from 'react'
import { myCalendarApi } from './api'
import { daysBeforeOptions, inputOf, repeatLabels } from './entries'
import type { EntryKind, MyEntry, MyEntryInput, Repeat } from './types'
import { DatePicker } from '@/shared/components/DatePicker'
import { Field, firstError } from '@/shared/components/Field'
import { Modal } from '@/shared/components/Modal'
import { saveFailure } from '@/shared/lib/saveFailure'

interface Props {
  kind: EntryKind
  /** The entry to edit, or null to add one. */
  entry: MyEntry | null
  /** The day a new one starts with, or '' to have it chosen in `month`. */
  date: string
  month: string
  today: string
  defaultDaysBefore: number
  returnFocusTo: RefObject<HTMLElement | null>
  onClose: () => void
  onSaved: (saved: MyEntryInput) => void
  onDelete: (entry: MyEntry) => void
}

/** Adds or edits a reminder or a note. A reminder's fields stand in two columns, so that all of them are in view. */
export function EntryModal({ kind, entry, date, month, today, defaultDaysBefore, returnFocusTo, onClose, onSaved, onDelete }: Props) {
  const [input, setInput] = useState<MyEntryInput>(() =>
    entry ? inputOf(entry) : { kind, title: '', details: null, date, time: null, daysBefore: kind === 'Reminder' ? defaultDaysBefore : 0, repeat: 'None', until: null },
  )
  const [errors, setErrors] = useState<Record<string, string[]>>({})
  const [formError, setFormError] = useState<string | null>(null)
  const change = (part: Partial<MyEntryInput>) => setInput((current) => ({ ...current, ...part }))

  const save = useMutation({
    mutationFn: (toSave: MyEntryInput) => myCalendarApi.save(entry?.id ?? null, toSave),
    onSuccess: (_, saved) => onSaved(saved),
    onError: (error) => {
      const { fieldErrors, formMessage } = saveFailure(error, ['title', 'details', 'date', 'time', 'daysBefore', 'repeat', 'until'], `Could not save the ${kind.toLowerCase()}. Please try again.`)
      setErrors(fieldErrors)
      setFormError(formMessage)
    },
  })

  function onSubmit(event: FormEvent) {
    event.preventDefault()
    setErrors({})
    setFormError(null)
    save.mutate({ ...input, title: input.title.trim(), details: input.details?.trim() || null, until: input.repeat === 'None' ? null : input.until })
  }

  const isReminder = kind === 'Reminder'
  const repeats = input.repeat !== 'None'
  const name = kind.toLowerCase()

  const day = (id: 'date' | 'until', label: string, min: string | undefined) => (
    <div className="field">
      <label id={`entry-${id}-label`} htmlFor={`entry-${id}`}>
        {label}
      </label>
      <DatePicker
        id={`entry-${id}`}
        labelId={`entry-${id}-label`}
        value={input[id] ?? ''}
        min={min}
        max="2099-12-31"
        today={today}
        openOn={id === 'until' ? input.date || undefined : `${month}-01`}
        onChange={(value) => change({ [id]: value })}
      />
      {firstError(errors, id) && (
        <span className="field-error" role="alert">
          {firstError(errors, id)}
        </span>
      )}
    </div>
  )
  const title = (
    <Field id="entry-title" label="Title" error={firstError(errors, 'title')}>
      <input id="entry-title" autoComplete="off" maxLength={120} value={input.title} onChange={(event) => change({ title: event.target.value })} />
    </Field>
  )
  const details = (
    <Field id="entry-details" label="Details (optional)" error={firstError(errors, 'details')}>
      <textarea id="entry-details" rows={3} maxLength={1000} value={input.details ?? ''} onChange={(event) => change({ details: event.target.value })} />
    </Field>
  )

  return (
    <Modal labelledBy="entry-heading" size={isReminder ? 'wide' : undefined} returnFocusTo={returnFocusTo} onClose={() => !save.isPending && onClose()}>
      <form className="stack" onSubmit={onSubmit} noValidate>
        <h2 id="entry-heading">{`${entry ? 'Edit' : 'Add'} ${name}`}</h2>
        {entry && entry.repeat !== 'None' && <p className="muted">Changes apply to every date of this reminder.</p>}
        {formError && (
          <div role="alert" className="alert alert--error">
            {formError}
          </div>
        )}
        {isReminder ? (
          <div className="form-columns">
            <div className="stack">
              {title}
              {day('date', repeats ? 'First date' : 'Date', today)}
              <Field id="entry-time" label="Time (optional)" error={firstError(errors, 'time')}>
                <input id="entry-time" type="time" value={input.time ?? ''} onChange={(event) => change({ time: event.target.value || null })} />
              </Field>
            </div>
            <div className="stack">
              <Field id="entry-days-before" label="Remind me" error={firstError(errors, 'daysBefore')}>
                <select id="entry-days-before" value={input.daysBefore} onChange={(event) => change({ daysBefore: Number(event.target.value) })}>
                  {daysBeforeOptions(input.daysBefore).map(({ value, label }) => (
                    <option key={value} value={value}>
                      {label}
                    </option>
                  ))}
                </select>
              </Field>
              <Field id="entry-repeat" label="Repeat" error={firstError(errors, 'repeat')}>
                <select id="entry-repeat" value={input.repeat} onChange={(event) => change({ repeat: event.target.value as Repeat })}>
                  {Object.entries(repeatLabels).map(([value, label]) => (
                    <option key={value} value={value}>
                      {label}
                    </option>
                  ))}
                </select>
              </Field>
              {repeats && day('until', 'Repeat until (optional)', input.date || today)}
              {repeats && input.until && (
                <button type="button" className="link-button" onClick={() => change({ until: null })}>
                  Repeat with no end
                </button>
              )}
              {details}
            </div>
          </div>
        ) : (
          <>
            {title}
            {day('date', 'Date', undefined)}
            {details}
          </>
        )}
        <div className="row row--actions">
          {entry && (
            <button type="button" className="btn btn-danger my-delete" onClick={() => onDelete(entry)} disabled={save.isPending}>
              Delete
            </button>
          )}
          <button type="button" className="btn" onClick={onClose} disabled={save.isPending}>
            Cancel
          </button>
          <button type="submit" className="btn btn-primary" disabled={save.isPending}>
            Save
          </button>
        </div>
      </form>
    </Modal>
  )
}
