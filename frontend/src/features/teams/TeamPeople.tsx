import { useState } from 'react'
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

const plural = (count: number, one: string) => `${count} ${count === 1 ? one : `${one}s`}`

function toggled(set: ReadonlySet<string>, id: string): Set<string> {
  const next = new Set(set)
  if (!next.delete(id)) next.add(id)
  return next
}

/**
 * One list of people with a Lead and a Member tick each. Those in the team when the dialog opened come first, its leads on top, and stay there, so
 * no row moves while someone is ticking. Someone whose account is switched off stays listed until they are taken out.
 */
export function TeamPeople({ team, people, leads, members, onLeads, onMembers, errors }: Props) {
  const [search, setSearch] = useState('')
  const wasLead = new Set(team?.leads.map((person) => person.id))
  const wasIn = new Set([...wasLead, ...(team?.members ?? []).map((person) => person.id)])
  const active = new Set(people.map((person) => person.id))
  const inactive = new Map([...(team?.leads ?? []), ...(team?.members ?? [])].filter((person) => !active.has(person.id)).map((person) => [person.id, person.name]))

  const rows: Row[] = [
    ...people.map((person) => ({ id: person.id, name: person.name, elsewhere: person.teamId !== team?.id ? person.teamName : null, active: true })),
    ...[...inactive].map(([id, name]) => ({ id, name, elsewhere: null, active: false })),
  ].sort((a, b) => Number(wasLead.has(b.id)) - Number(wasLead.has(a.id)) || a.name.localeCompare(b.name))
  const shown = rows.filter((row) => matches(row.name, search))
  const groups = [
    { label: 'In this team', rows: shown.filter((row) => wasIn.has(row.id)) },
    { label: 'Everyone else', rows: shown.filter((row) => !wasIn.has(row.id)) },
  ].filter((group) => group.rows.length > 0)
  const long = rows.length >= SEARCH_FROM

  function note(row: Row): string | null {
    if (!row.active) return 'Inactive account'
    return row.elsewhere && `${members.has(row.id) ? 'Moves from' : 'In'} ${row.elsewhere}`
  }

  return (
    <div className={long ? 'team-people team-people--long' : 'team-people'}>
      <div className="team-people__head">
        <span className="team-people__title">People</span>
        <span className="field-hint" role="status">{`${plural(leads.size, 'lead')}, ${plural(members.size, 'member')}`}</span>
      </div>
      {long && (
        <div className="field">
          <input
            type="search"
            aria-label="Search people"
            placeholder="Search by name"
            autoComplete="off"
            value={search}
            onChange={(event) => setSearch(event.target.value)}
            // Enter in a search box would submit the form around it.
            onKeyDown={(event) => event.key === 'Enter' && event.preventDefault()}
          />
        </div>
      )}
      <div className="team-people__scroll">
        {rows.length === 0 ? (
          <p className="muted team-people__empty">There is nobody to choose yet. Add accounts in Users first.</p>
        ) : shown.length === 0 ? (
          <p className="muted team-people__empty">Nobody matches.</p>
        ) : (
          <table className="team-people__table" aria-label="People">
            <thead>
              <tr>
                <th scope="col">Name</th>
                <th scope="col">Lead</th>
                <th scope="col">Member</th>
              </tr>
            </thead>
            {groups.map((group) => (
              <tbody key={group.label}>
                {wasIn.size > 0 && (
                  <tr className="team-people__group">
                    <th scope="rowgroup" colSpan={3}>
                      {group.label}
                    </th>
                  </tr>
                )}
                {group.rows.map((row) => {
                  const text = note(row)
                  const noteId = text ? `team-note-${row.id}` : undefined
                  return (
                    <tr key={row.id}>
                      <th scope="row">
                        {row.name}
                        {text && (
                          <span id={noteId} className="team-people__note">
                            {text}
                          </span>
                        )}
                      </th>
                      <td>
                        <label>
                          <input
                            type="checkbox"
                            aria-label={`${row.name}, lead`}
                            checked={leads.has(row.id)}
                            // An account that is switched off can stay a lead, but not become one.
                            disabled={!row.active && !wasLead.has(row.id)}
                            onChange={() => onLeads(toggled(leads, row.id))}
                          />
                        </label>
                      </td>
                      <td>
                        <label>
                          <input
                            type="checkbox"
                            aria-label={`${row.name}, member`}
                            aria-describedby={noteId}
                            checked={members.has(row.id)}
                            disabled={!row.active && !team?.members.some((person) => person.id === row.id)}
                            onChange={() => onMembers(toggled(members, row.id))}
                          />
                        </label>
                      </td>
                    </tr>
                  )
                })}
              </tbody>
            ))}
          </table>
        )}
      </div>
      {errors.map((error) => (
        <p key={error} className="field-error" role="alert">
          {error}
        </p>
      ))}
    </div>
  )
}
