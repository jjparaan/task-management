import { useMutation } from '@tanstack/react-query'
import { useState } from 'react'
import type { FormEvent, RefObject } from 'react'
import { calendarApi } from './api'
import { monthLabel } from '@/shared/lib/month'
import type { AutoAssignMode, AutoAssignOptions, Calendar, Plan } from './types'
import { Modal } from '@/shared/components/Modal'
import { Toggle } from '@/shared/components/Toggle'
import { saveFailure } from '@/shared/lib/saveFailure'

interface Props {
  calendar: Calendar
  returnFocusTo: RefObject<HTMLElement | null>
  onClose: () => void
  onPlanned: (options: AutoAssignOptions, plan: Plan) => void
}

const modes: { value: AutoAssignMode; label: string; hint: string }[] = [
  { value: 'FillEmpty', label: 'Fill empty places', hint: 'Keeps everyone already assigned and fills the days that are short.' },
  { value: 'StartOver', label: 'Redo auto-assigned days', hint: 'Also replaces what an earlier auto-assign placed after today. Days set by hand stay.' },
]

/** The choices for a plan. It is only worked out and shown; saving comes after. */
export function AutoAssignModal({ calendar, returnFocusTo, onClose, onPlanned }: Props) {
  const [includeWeekends, setIncludeWeekends] = useState(false)
  const [includeHolidays, setIncludeHolidays] = useState(false)
  const [mode, setMode] = useState<AutoAssignMode>('FillEmpty')
  const options: AutoAssignOptions = { month: calendar.month, includeWeekends, includeHolidays, mode }

  const plan = useMutation({
    mutationFn: () => calendarApi.preview(calendar.teamId, options),
    onSuccess: (result) => onPlanned(options, result),
  })

  function onSubmit(event: FormEvent) {
    event.preventDefault()
    plan.mutate()
  }

  return (
    <Modal labelledBy="auto-heading" returnFocusTo={returnFocusTo} onClose={() => !plan.isPending && onClose()}>
      <form className="stack" onSubmit={onSubmit} noValidate>
        <h2 id="auto-heading">Auto-assign {monthLabel(calendar.month)}</h2>
        <p className="muted">
          Shares the days after today evenly between the members of {calendar.teamName}, {calendar.membersPerDay} a day. Days off are respected.
        </p>
        {plan.isError && (
          <div role="alert" className="alert alert--error">
            {saveFailure(plan.error, [], 'Could not work out a plan. Please try again.').formMessage}
          </div>
        )}
        <div>
          <Toggle id="auto-weekends" label="Include weekends" checked={includeWeekends} onChange={setIncludeWeekends} />
          <Toggle id="auto-holidays" label="Include holidays" checked={includeHolidays} onChange={setIncludeHolidays} />
        </div>
        <fieldset className="choices">
          <legend>What to do with days already set</legend>
          {modes.map(({ value, label, hint }) => (
            <div key={value} className="choices__row">
              <input id={`auto-${value}`} type="radio" name="auto-mode" value={value} checked={mode === value} aria-describedby={`auto-${value}-hint`} onChange={() => setMode(value)} />
              <div>
                <label htmlFor={`auto-${value}`}>{label}</label>
                <p id={`auto-${value}-hint`} className="field-hint">
                  {hint}
                </p>
              </div>
            </div>
          ))}
        </fieldset>
        <div className="row row--actions">
          <button type="button" className="btn" onClick={onClose} disabled={plan.isPending}>
            Cancel
          </button>
          <button type="submit" className="btn btn-primary" disabled={plan.isPending}>
            Preview plan
          </button>
        </div>
      </form>
    </Modal>
  )
}
