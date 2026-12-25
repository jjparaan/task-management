import { useState } from 'react'
import { matches } from '@/shared/lib/matches'

export interface PickerPerson {
  id: string
  name: string
  /** A few words beside the name, e.g. "8 days" or "Moves from Alpha". */
  note?: string
  /** Cannot be ticked; `note` says why. */
  disabled?: boolean
}

interface Props {
  id: string
  label: string
  people: PickerPerson[]
  selected: ReadonlySet<string>
  onChange: (selected: Set<string>) => void
  error?: string
  /** What to say when there is nobody to choose from. */
  empty?: string
}

/** From this many people on, a search box helps more than it takes room. */
const SEARCH_FROM = 8

/** A tick list of people that scrolls inside itself, with a search box when it is long. */
export function PeoplePicker({ id, label, people, selected, onChange, error, empty = 'There is nobody to choose.' }: Props) {
  const [search, setSearch] = useState('')
  const shown = people.filter((person) => matches(person.name, search))

  function toggle(personId: string) {
    const next = new Set(selected)
    if (!next.delete(personId)) next.add(personId)
    onChange(next)
  }

  return (
    <fieldset className="people" aria-describedby={error ? `${id}-error` : undefined}>
      <legend>
        {label} <span className="people__count">{selected.size} chosen</span>
      </legend>
      {people.length >= SEARCH_FROM && (
        <div className="field">
          <input
            type="search"
            aria-label={`Search ${label.toLowerCase()}`}
            placeholder="Search by name"
            autoComplete="off"
            value={search}
            onChange={(event) => setSearch(event.target.value)}
            // Enter in a search box would submit the form around it.
            onKeyDown={(event) => event.key === 'Enter' && event.preventDefault()}
          />
        </div>
      )}
      {people.length === 0 ? (
        <p className="muted">{empty}</p>
      ) : shown.length === 0 ? (
        <p className="muted">Nobody matches.</p>
      ) : (
        <ul className="people__list">
          {shown.map((person) => (
            <li key={person.id} className="people__row">
              <input
                id={`${id}-${person.id}`}
                type="checkbox"
                checked={selected.has(person.id)}
                disabled={person.disabled}
                aria-describedby={person.note ? `${id}-${person.id}-note` : undefined}
                onChange={() => toggle(person.id)}
              />
              <label htmlFor={`${id}-${person.id}`}>{person.name}</label>
              {person.note && (
                <span id={`${id}-${person.id}-note`} className="people__note">
                  {person.note}
                </span>
              )}
            </li>
          ))}
        </ul>
      )}
      {error && (
        <p id={`${id}-error`} className="field-error" role="alert">
          {error}
        </p>
      )}
    </fieldset>
  )
}
