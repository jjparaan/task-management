import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useRef, useState } from 'react'
import { TEAMS_KEY, teamsApi } from './api'
import { ArchiveTeamModal } from './ArchiveTeamModal'
import { TeamModal } from './TeamModal'
import type { Person, Team } from './types'
import { FilterBar, SelectFilter, TextFilter } from '@/shared/components/FilterBar'
import { FirstLoad } from '@/shared/components/FirstLoad'
import { Presence } from '@/shared/components/Presence'
import { TableShapes } from '@/shared/components/Shapes'
import { SortableHeader } from '@/shared/components/SortableHeader'
import { SortSelect } from '@/shared/components/SortSelect'
import { matches } from '@/shared/lib/matches'
import { notify } from '@/shared/lib/notify'
import { saveFailure } from '@/shared/lib/saveFailure'
import { sortRows, type Sort, type SortColumn } from '@/shared/lib/sorting'

type SortKey = 'name' | 'leads' | 'members' | 'status'

const columns: SortColumn<SortKey>[] = [
  { key: 'name', label: 'Name' },
  { key: 'leads', label: 'Leads' },
  { key: 'members', label: 'Members' },
  { key: 'status', label: 'Status' },
]
const names = (people: Person[]) => people.map((person) => person.name).join(', ')
const shapes = columns.map(({ key, label }) => ({ label, kind: key === 'status' ? ('badge' as const) : ('text' as const) }))
const sortValues: Record<SortKey, (team: Team) => string | number> = {
  name: (team) => team.name,
  leads: (team) => names(team.leads),
  members: (team) => team.members.length,
  status: (team) => (team.isArchived ? 'Archived' : 'Active'),
}

type Dialog = { kind: 'edit'; team: Team | null } | { kind: 'archive'; team: Team }

export function TeamsPage() {
  const queryClient = useQueryClient()
  const [dialog, setDialog] = useState<Dialog | null>(null)
  const opener = useRef<HTMLElement | null>(null)
  const [name, setName] = useState('')
  const [person, setPerson] = useState('')
  const [status, setStatus] = useState('')
  const [sort, setSort] = useState<Sort<SortKey>>({ by: 'name', dir: 'asc' })

  const query = useQuery({ queryKey: TEAMS_KEY, queryFn: teamsApi.teams })
  const all = query.data?.teams ?? []
  const shown = sortRows(all, sort, sortValues).filter(
    (team) =>
      matches(team.name, name) &&
      (person.trim() === '' || [...team.leads, ...team.members].some((p) => matches(p.name, person))) &&
      (status === '' || (status === 'archived') === team.isArchived),
  )

  function finished(message: string) {
    setDialog(null)
    notify.success(message)
    void queryClient.invalidateQueries({ queryKey: TEAMS_KEY })
    void queryClient.invalidateQueries({ queryKey: ['calendar'] })
  }

  const restore = useMutation({
    mutationFn: (team: Team) => teamsApi.restore(team.id),
    onSuccess: (team) => finished(`${team.name} is active again.`),
    onError: (error) => notify.error(saveFailure(error, [], 'Could not restore the team. Please try again.').formMessage ?? ''),
  })

  const open = (next: Dialog) => (event: { currentTarget: HTMLElement }) => {
    opener.current = event.currentTarget
    setDialog(next)
  }

  return (
    <div className="stack">
      <div className="row row--between">
        <h1>Teams</h1>
        <button type="button" className="btn btn-primary" disabled={!query.data} onClick={open({ kind: 'edit', team: null })}>
          Add team
        </button>
      </div>

      <FilterBar label="Filter teams">
        <TextFilter id="teams-name" label="Name" value={name} onChange={setName} />
        <TextFilter id="teams-person" label="Lead or member" value={person} onChange={setPerson} />
        <SelectFilter
          id="teams-status"
          label="Status"
          value={status}
          onChange={setStatus}
          options={[
            { value: '', label: 'All statuses' },
            { value: 'active', label: 'Active' },
            { value: 'archived', label: 'Archived' },
          ]}
        />
        <SortSelect id="teams-sort" columns={columns} sort={sort} onSort={setSort} phoneOnly />
      </FilterBar>

      <FirstLoad pending={query.isPending} label="Loading teams…" shapes={<TableShapes columns={shapes} rows={3} actions={2} />}>
        {query.isError && (
          <div role="alert" className="alert alert--error">
            Could not load teams. Please try again.
          </div>
        )}
        {query.data && shown.length === 0 && <p>{all.length === 0 ? 'No teams yet. Add one to start its schedule.' : 'No teams match.'}</p>}
        {shown.length > 0 && (
          <table className="data-table" aria-label="Teams">
            <thead>
              <tr>
                {columns.map((column) => (
                  <SortableHeader key={column.key} column={column} sort={sort} onSort={setSort} />
                ))}
                <th scope="col" className="data-col--actions">
                  <span className="sr-only">Actions</span>
                </th>
              </tr>
            </thead>
            <tbody>
              {shown.map((team) => (
                <tr key={team.id} className={team.isArchived ? 'data-row--inactive' : undefined}>
                  <th scope="row" data-label="Name">
                    {team.name}
                  </th>
                  <td data-label="Leads">{names(team.leads) || <span className="muted">None</span>}</td>
                  <td data-label="Members">
                    {team.members.length > 0 ? `${team.members.length}: ${names(team.members)}` : <span className="muted">None</span>}
                  </td>
                  <td data-label="Status">
                    <span className={`badge ${team.isArchived ? '' : 'badge--good'}`}>{team.isArchived ? 'Archived' : 'Active'}</span>
                  </td>
                  <td className="data-cell--actions">
                    <span className="row row--nowrap">
                      {team.isArchived ? (
                        <button type="button" className="btn" aria-label={`Restore ${team.name}`} disabled={restore.isPending} onClick={() => restore.mutate(team)}>
                          Restore
                        </button>
                      ) : (
                        <>
                          <button type="button" className="btn" aria-label={`Edit ${team.name}`} onClick={open({ kind: 'edit', team })}>
                            Edit
                          </button>
                          <button type="button" className="btn" aria-label={`Archive ${team.name}`} onClick={open({ kind: 'archive', team })}>
                            Archive
                          </button>
                        </>
                      )}
                    </span>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </FirstLoad>

      <Presence>
        {dialog?.kind === 'edit' && (
          <TeamModal
            team={dialog.team}
            people={query.data?.people ?? []}
            returnFocusTo={opener}
            onClose={() => setDialog(null)}
            onSaved={() => finished(dialog.team ? 'Team saved.' : 'Team added.')}
          />
        )}
      </Presence>
      <Presence>
        {dialog?.kind === 'archive' && (
          <ArchiveTeamModal team={dialog.team} returnFocusTo={opener} onClose={() => setDialog(null)} onArchived={() => finished(`${dialog.team.name} is archived.`)} />
        )}
      </Presence>
    </div>
  )
}
