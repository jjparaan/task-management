import { useMutation } from '@tanstack/react-query'
import { useState } from 'react'
import type { FormEvent, RefObject } from 'react'
import { teamsApi } from './api'
import type { Person, PersonOption, Team } from './types'
import { ApiError } from '@/shared/api/client'
import { ConfirmAssignmentsModal } from '@/shared/components/ConfirmAssignmentsModal'
import { Field, firstError } from '@/shared/components/Field'
import { Modal } from '@/shared/components/Modal'
import { PeoplePicker } from '@/shared/components/PeoplePicker'
import type { PickerPerson } from '@/shared/components/PeoplePicker'
import { saveFailure } from '@/shared/lib/saveFailure'

interface Props {
  /** The team to edit, or null to add one. */
  team: Team | null
  people: PersonOption[]
  returnFocusTo: RefObject<HTMLElement | null>
  onClose: () => void
  onSaved: (team: Team) => void
}

const ids = (people: Person[] = []) => new Set(people.map((person) => person.id))

/** Everyone who can be chosen, plus those already there whose account is switched off: they stay until someone takes them out. */
function choices(people: PersonOption[], current: Person[], note: (person: PersonOption) => string | undefined): PickerPerson[] {
  const offered = ids(people.map((person) => ({ ...person, isActive: true })))
  return [
    ...people.map((person) => ({ id: person.id, name: person.name, note: note(person) })),
    ...current.filter((person) => !offered.has(person.id)).map((person) => ({ id: person.id, name: person.name, note: 'Inactive account' })),
  ].sort((a, b) => a.name.localeCompare(b.name))
}

/** Add or edit a team: its name, who leads it and who is in it. */
export function TeamModal({ team, people, returnFocusTo, onClose, onSaved }: Props) {
  const [name, setName] = useState(team?.name ?? '')
  const [leads, setLeads] = useState(() => ids(team?.leads))
  const [members, setMembers] = useState(() => ids(team?.members))
  const [errors, setErrors] = useState<Record<string, string[]>>({})
  const [formError, setFormError] = useState<string | null>(null)
  const [question, setQuestion] = useState<ApiError | null>(null)

  const save = useMutation({
    mutationFn: (confirm: boolean) => teamsApi.save(team?.id ?? null, { name: name.trim(), leadIds: [...leads], memberIds: [...members], confirm }),
    onSuccess: onSaved,
    onError: (error) => {
      if (error instanceof ApiError && error.confirmDates) return setQuestion(error)
      setQuestion(null)
      const { fieldErrors, formMessage } = saveFailure(error, ['name', 'leadIds', 'memberIds'], 'Could not save the team. Please try again.')
      setErrors(fieldErrors)
      setFormError(formMessage)
    },
  })

  if (question) {
    const moving = people.filter((person) => members.has(person.id) && person.teamId && person.teamId !== team?.id)
    const leaving = (team?.members ?? []).filter((person) => !members.has(person.id))
    const affected = [...moving, ...leaving]
    const action = affected.length === 1 ? `${moving.length ? 'Move' : 'Remove'} ${affected[0].name}` : 'Save team'
    return (
      <ConfirmAssignmentsModal
        title={affected.length === 1 ? `${action}?` : `Move or remove ${affected.length} people?`}
        message={question.message}
        dates={question.confirmDates ?? []}
        action={action}
        busy={save.isPending}
        onConfirm={() => save.mutate(true)}
        onClose={() => setQuestion(null)}
      />
    )
  }

  function onSubmit(event: FormEvent) {
    event.preventDefault()
    setErrors({})
    setFormError(null)
    save.mutate(false)
  }

  return (
    <Modal labelledBy="team-heading" returnFocusTo={returnFocusTo} onClose={() => !save.isPending && onClose()}>
      <form className="stack" onSubmit={onSubmit} noValidate>
        <h2 id="team-heading">{team ? `Edit ${team.name}` : 'Add a team'}</h2>
        {formError && (
          <div role="alert" className="alert alert--error">
            {formError}
          </div>
        )}
        <Field id="teamName" label="Name" error={firstError(errors, 'name')}>
          <input id="teamName" autoComplete="off" value={name} onChange={(event) => setName(event.target.value)} />
        </Field>
        <PeoplePicker
          id="team-leads"
          label="Leads"
          people={choices(people, team?.leads ?? [], () => undefined)}
          selected={leads}
          onChange={setLeads}
          error={firstError(errors, 'leadIds')}
        />
        <PeoplePicker
          id="team-members"
          label="Members"
          people={choices(people, team?.members ?? [], (person) =>
            person.teamId && person.teamId !== team?.id ? `${members.has(person.id) ? 'Moves from' : 'In'} ${person.teamName}` : undefined,
          )}
          selected={members}
          onChange={setMembers}
          error={firstError(errors, 'memberIds')}
        />
        <p className="field-hint">Leads manage the calendar. Only members are assigned to days, so tick a lead in both lists if they take turns too.</p>
        <div className="row row--actions">
          <button type="button" className="btn" onClick={onClose} disabled={save.isPending}>
            Cancel
          </button>
          <button type="submit" className="btn btn-primary" disabled={save.isPending}>
            {team ? 'Save' : 'Add team'}
          </button>
        </div>
      </form>
    </Modal>
  )
}
