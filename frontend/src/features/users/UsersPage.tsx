import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useRef, useState } from 'react'
import { usersApi } from './api'
import { AddUserModal } from './AddUserModal'
import { EditUserModal } from './EditUserModal'
import type { User } from './types'
import { FilterBar, SelectFilter, TextFilter } from '@/shared/components/FilterBar'
import { FirstLoad } from '@/shared/components/FirstLoad'
import { Presence } from '@/shared/components/Presence'
import { TableShapes } from '@/shared/components/Shapes'
import { SortableHeader } from '@/shared/components/SortableHeader'
import { SortSelect } from '@/shared/components/SortSelect'
import { matches } from '@/shared/lib/matches'
import { notify } from '@/shared/lib/notify'
import { sortRows, type Sort, type SortColumn } from '@/shared/lib/sorting'

type SortKey = 'name' | 'username' | 'role' | 'status'

const columns: SortColumn<SortKey>[] = [
  { key: 'name', label: 'Name' },
  { key: 'username', label: 'Username' },
  { key: 'role', label: 'Role' },
  { key: 'status', label: 'Status' },
]
const shapes = columns.map(({ key, label }) => ({ label, kind: key === 'role' || key === 'status' ? ('badge' as const) : ('text' as const) }))
const sortValues: Record<SortKey, (user: User, index: number) => string | number> = {
  name: (user) => user.fullName,
  username: (_, index) => index, // the server lists accounts by username
  role: (user) => user.roles.join(', '),
  status: (user) => `${user.isActive ? 'Active' : 'Inactive'}${user.isLocked ? ' Locked' : ''}`,
}

export function UsersPage() {
  const queryClient = useQueryClient()
  const [adding, setAdding] = useState(false)
  const [editing, setEditing] = useState<User | null>(null)
  const [name, setName] = useState('')
  const [username, setUsername] = useState('')
  const [sort, setSort] = useState<Sort<SortKey>>({ by: 'username', dir: 'asc' })
  const [roleChoice, setRoleChoice] = useState('')
  const addOpener = useRef<HTMLElement | null>(null)
  const editOpener = useRef<HTMLElement | null>(null)

  const users = useQuery({ queryKey: ['admin', 'users'], queryFn: usersApi.users })
  const all = users.data ?? []
  const roles = [...new Set(all.flatMap((user) => user.roles))].sort((a, b) => a.localeCompare(b))
  // An edit can leave nobody in the chosen role; the dropdown then shows, and means, "All roles" again.
  const role = roles.includes(roleChoice) ? roleChoice : ''
  const shown = sortRows(all, sort, sortValues).filter(
    (user) => matches(user.fullName, name) && matches(user.username, username) && (role === '' || user.roles.includes(role)),
  )

  return (
    <div className="stack">
      <div className="row row--between">
        <h1>Users</h1>
        <button
          type="button"
          className="btn btn-primary"
          onClick={(event) => {
            addOpener.current = event.currentTarget
            setAdding(true)
          }}
        >
          Add user
        </button>
      </div>

      <FilterBar label="Filter users">
        <TextFilter id="users-name" label="Name" value={name} onChange={setName} />
        <TextFilter id="users-username" label="Username" value={username} onChange={setUsername} />
        <SelectFilter
          id="users-role"
          label="Role"
          value={role}
          onChange={setRoleChoice}
          options={[{ value: '', label: 'All roles' }, ...roles.map((value) => ({ value, label: value }))]}
        />
        <SortSelect id="users-sort" columns={columns} sort={sort} onSort={setSort} phoneOnly />
      </FilterBar>

      <FirstLoad pending={users.isPending} label="Loading users…" shapes={<TableShapes columns={shapes} actions={1} />}>
        {users.isError && (
          <div role="alert" className="alert alert--error">
            Could not load users. Please try again.
          </div>
        )}
        {users.data && shown.length === 0 && <p>No users match.</p>}
        {shown.length > 0 && (
          <table className="data-table" aria-label="Users">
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
              {shown.map((user) => (
                <tr key={user.id} className={user.isActive ? undefined : 'data-row--inactive'}>
                  <th scope="row" data-label="Name">
                    {user.fullName}
                  </th>
                  <td data-label="Username" className="users-username">
                    {user.username}
                  </td>
                  <td data-label="Role">
                    {user.roles.map((role) => (
                      <span key={role} className="badge">
                        {role}
                      </span>
                    ))}
                  </td>
                  <td data-label="Status">
                    <span className="users-status">
                      <span className={`badge ${user.isActive ? 'badge--good' : 'badge--bad'}`}>{user.isActive ? 'Active' : 'Inactive'}</span>
                      {user.isLocked && <span className="badge badge--bad">Locked</span>}
                    </span>
                  </td>
                  <td className="data-cell--actions">
                    {user.canManage && (
                      <button
                        type="button"
                        className="btn"
                        aria-label={`Edit ${user.fullName}`}
                        onClick={(event) => {
                          editOpener.current = event.currentTarget
                          setEditing(user)
                        }}
                      >
                        Edit
                      </button>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </FirstLoad>

      <Presence>
        {adding && (
          <AddUserModal
            returnFocusTo={addOpener}
            onClose={() => setAdding(false)}
            onAdded={() => {
              setAdding(false)
              notify.success('User added.')
              void queryClient.invalidateQueries({ queryKey: ['admin', 'users'] })
            }}
          />
        )}
      </Presence>

      <Presence>
        {editing && (
          <EditUserModal
            key={editing.id}
            user={editing}
            returnFocusTo={editOpener}
            onClose={() => setEditing(null)}
            onSaved={() => {
              setEditing(null)
              notify.success('User saved.')
              void queryClient.invalidateQueries({ queryKey: ['admin'] })
              void queryClient.invalidateQueries({ queryKey: ['calendar'] })
            }}
          />
        )}
      </Presence>
    </div>
  )
}
