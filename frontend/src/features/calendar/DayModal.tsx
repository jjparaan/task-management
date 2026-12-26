import { useMutation } from '@tanstack/react-query'
import { useState } from 'react'
import type { FormEvent, RefObject } from 'react'
import { calendarApi } from './api'
import { DayNotes } from './DayNotes'
import { notesOn } from './notes'
import type { Calendar, CalendarDay } from './types'
import { ApiError } from '@/shared/api/client'
import { firstError } from '@/shared/components/Field'
import { Modal } from '@/shared/components/Modal'
import { PeoplePicker } from '@/shared/components/PeoplePicker'
import type { PickerPerson } from '@/shared/components/PeoplePicker'
import { formatDay } from '@/shared/lib/format'
import { saveFailure } from '@/shared/lib/saveFailure'

interface Props {
  calendar: Calendar
  day: CalendarDay
  returnFocusTo: RefObject<HTMLElement | null>
  /** Fetches the month again after someone else changed the day; gives back the fresh one. */
  onStale: () => Promise<Calendar | undefined>
  onClose: () => void
  onSaved: () => void
}

const idsOf = (day: CalendarDay) => day.people.map((person) => person.userId)
const plural = (days: number) => `${days} ${days === 1 ? 'day' : 'days'} this month`

/** Who is available on one day, set by hand, and beside it why names were moved to or from it. */
export function DayModal({ calendar, day: opened, returnFocusTo, onStale, onClose, onSaved }: Props) {
  // The names the edit started from: the server refuses the save if the day no longer has them.
  const [base, setBase] = useState(() => idsOf(opened))
  const [selected, setSelected] = useState(() => new Set(base))
  const [errors, setErrors] = useState<Record<string, string[]>>({})
  const [formError, setFormError] = useState<string | null>(null)
  const day = calendar.days.find((d) => d.date === opened.date) ?? opened

  const notes = notesOn(calendar, day.date)

  const save = useMutation({
    mutationFn: () => calendarApi.saveDay(calendar.teamId, day.date, [...selected], base),
    onSuccess: onSaved,
    onError: async (error) => {
      const { fieldErrors, formMessage } = saveFailure(error, ['userIds'], 'Could not save the day. Please try again.')
      setErrors(fieldErrors)
      setFormError(formMessage)
      if (error instanceof ApiError && error.status === 409) {
        const fresh = (await onStale())?.days.find((d) => d.date === opened.date)
        if (!fresh) return
        setBase(idsOf(fresh))
        setSelected(new Set(idsOf(fresh)))
      }
    },
  })

  const people: PickerPerson[] = calendar.members
    .filter((member) => member.canAssign || base.includes(member.userId))
    .map((member) => {
      const off = day.daysOff?.includes(member.userId) ?? false
      const note = off ? (day.onLeave?.includes(member.userId) ? 'Unexpected leave' : 'Day off') : !member.canAssign ? 'No longer in this team' : plural(member.days)
      return { id: member.userId, name: member.name, note, disabled: off && !base.includes(member.userId) }
    })

  function onSubmit(event: FormEvent) {
    event.preventDefault()
    setErrors({})
    setFormError(null)
    save.mutate()
  }

  const picker = (
    <PeoplePicker
      id="day-people"
      label="Available"
      people={people}
      selected={selected}
      onChange={setSelected}
      error={firstError(errors, 'userIds')}
      empty="This team has no active members yet."
    />
  )

  return (
    <Modal size={notes.length > 0 ? 'wide' : undefined} labelledBy="day-heading" returnFocusTo={returnFocusTo} onClose={() => !save.isPending && onClose()}>
      <form className={notes.length > 0 ? 'stack modal-fill' : 'stack'} onSubmit={onSubmit} noValidate>
        <div>
          <h2 id="day-heading">{formatDay(day.date)}</h2>
          <p className="muted">
            {day.holiday && `${day.holiday}. `}
            {calendar.membersPerDay} needed each day.
          </p>
        </div>
        {formError && (
          <div role="alert" className="alert alert--error">
            {formError}
          </div>
        )}
        {notes.length > 0 ? (
          <div className="modal-columns">
            <div className="modal-columns__main">{picker}</div>
            <DayNotes notes={notes} date={day.date} />
          </div>
        ) : (
          picker
        )}
        <div className="row row--actions">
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
