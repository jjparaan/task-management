import { useRef, useState } from 'react'
import type { ReactNode } from 'react'
import type { PersonOption, Team } from './types'
import { matches } from '@/shared/lib/matches'

interface Props {
  team: Team | null
  people: PersonOption[]
  leads: ReadonlySet<string>
  members: ReadonlySet<string>
  onLeads: (leads: Set<string>) => void
  onMembers: (members: Set<string>) => void
  errors: string[]
  /** What goes above the chosen people: the team's name. */
  children: ReactNode
}

interface Row {
  id: string
  name: string
  /** The team they are a member of now, when it is another one. */
  elsewhere: string | null
  active: boolean
}

/** From this many people on, a search box helps more than it takes room. */
const SEARCH_FROM = 8

function toggled(set: ReadonlySet<string>, id: string): Set<string> {
  const next = new Set(set)
  if (!next.delete(id)) next.add(id)
  return next
}

/**
 * Who leads the team and who is in it. The chosen people stay in view on one side; on the other everyone is listed once, in
 * columns, with a Lead and a Member tick. Someone whose account is switched off stays listed until they are taken out.
 */
export function TeamPeople({ team, people, leads, members, onLeads, onMembers, errors, children }: Props) {
  const [search, setSearch] = useState('')
  const listRef = useRef<HTMLDivElement>(null)
  // While a search narrows the list it keeps the height it had, so the dialog and its buttons do not jump.
  const [heldHeight, setHeldHeight] = useState<number>()
  const active = new Set(people.map((person) => person.id))
  const inactive = new Map([...(team?.leads ?? []), ...(team?.members ?? [])].filter((person) => !active.has(person.id)).map((person) => [person.id, person.name]))
  const was = (group: 'leads' | 'members', id: string) => team?.[group].some((person) => person.id === id) ?? false

  const rows: Row[] = [
    ...people.map((person) => ({ id: person.id, name: person.name, elsewhere: person.teamId !== team?.id ? person.teamName : null, active: true })),
    ...[...inactive].map(([id, name]) => ({ id, name, elsewhere: null, active: false })),
  ].sort((a, b) => a.name.localeCompare(b.name))
  const shown = rows.filter((row) => matches(row.name, search))

  function note(row: Row): string | null {
    if (!row.active) return 'Inactive account'
    return row.elsewhere && `${members.has(row.id) ? 'Moves from' : 'In'} ${row.elsewhere}`
  }

  function onSearch(text: string) {
    setHeldHeight((held) => (text ? (held ?? listRef.current?.offsetHeight) : undefined))
    setSearch(text)
  }

  return (
    <div className="team-form">
      <div className="team-form__side">
        {children}
        <Chosen label="Leads" people={rows.filter((row) => leads.has(row.id)).map((row) => ({ ...row, note: null }))} />
        <Chosen label="Members" people={rows.filter((row) => members.has(row.id)).map((row) => ({ ...row, note: row.elsewhere && note(row) }))} />
        {errors.map((error) => (
          <p key={error} className="field-error" role="alert">
            {error}
          </p>
        ))}
      </div>
      <section className="panel team-form__pick" aria-labelledby="team-pick-heading">
        <div className="panel__head">
          <h3 id="team-pick-heading">People to choose from</h3>
          {rows.length >= SEARCH_FROM && (
            <div className="field team-form__search">
              <input
                type="search"
                aria-label="Search people"
                placeholder="Search by name"
                autoComplete="off"
                value={search}
                onChange={(event) => onSearch(event.target.value)}
                // Enter in a search box would submit the form around it.
                onKeyDown={(event) => event.key === 'Enter' && event.preventDefault()}
              />
            </div>
          )}
        </div>
        <div ref={listRef} className="panel__body team-pick" style={{ flexBasis: heldHeight }}>
          {rows.length === 0 ? (
            <p className="muted team-pick__empty">There is nobody to choose yet. Add accounts in Users first.</p>
          ) : shown.length === 0 ? (
            <p className="muted team-pick__empty">Nobody matches.</p>
          ) : (
            <ul className="team-pick__list" aria-label="People">
              {shown.map((row) => {
                const text = note(row)
                const noteId = text ? `team-note-${row.id}` : undefined
                return (
                  <li key={row.id} className="team-pick__row">
                    <span className="team-pick__name">
                      {row.name}
                      {text && (
                        <span id={noteId} className="team-pick__note">
                          {text}
                        </span>
                      )}
                    </span>
                    {/* An account that is switched off can stay what it was, but not become anything new. */}
                    <label>
                      <input
                        type="checkbox"
                        aria-label={`${row.name}, lead`}
                        checked={leads.has(row.id)}
                        disabled={!row.active && !was('leads', row.id)}
                        onChange={() => onLeads(toggled(leads, row.id))}
                      />
                      Lead
                    </label>
                    <label>
                      <input
                        type="checkbox"
                        aria-label={`${row.name}, member`}
                        aria-describedby={noteId}
                        checked={members.has(row.id)}
                        disabled={!row.active && !was('members', row.id)}
                        onChange={() => onMembers(toggled(members, row.id))}
                      />
                      Member
                    </label>
                  </li>
                )
              })}
            </ul>
          )}
        </div>
      </section>
    </div>
  )
}

/** The names chosen so far, to check at a glance before saving. */
function Chosen({ label, people }: { label: string; people: { id: string; name: string; note: string | null }[] }) {
  return (
    <section className={`panel team-chosen team-chosen--${label.toLowerCase()}`} aria-label={`Chosen ${label.toLowerCase()}`}>
      <div className="panel__head">
        <h3>{label}</h3>
        <span className="muted">{people.length}</span>
      </div>
      <div className="panel__body">
        {people.length === 0 ? (
          <p className="muted">None yet</p>
        ) : (
          <ul>
            {people.map((person) => (
              <li key={person.id}>
                {person.name}
                {person.note && <span className="team-pick__note">{person.note}</span>}
              </li>
            ))}
          </ul>
        )}
      </div>
    </section>
  )
}
