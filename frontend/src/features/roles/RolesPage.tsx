import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useRef, useState } from 'react'
import type { FormEvent } from 'react'
import { AddRoleModal } from './AddRoleModal'
import { DeleteRoleModal } from './DeleteRoleModal'
import { rolesApi } from './api'
import { RoleDetail } from './RoleDetail'
import { RoleList } from './RoleList'
import { RolesShapes } from './RolesShapes'
import { ACTIONS_HINT_ID, errorId, isReserved, plural } from './roleHelpers'
import { ApiError } from '@/shared/api/client'
import type { PermissionInfo, RoleAccess, RoleUpdate, RolesMatrix } from './types'
import type { PermissionKey } from '@/features/auth'
import { useAuth } from '@/features/auth'
import { firstError } from '@/shared/components/Field'
import { FirstLoad } from '@/shared/components/FirstLoad'
import { Presence } from '@/shared/components/Presence'
import { splitErrors } from '@/shared/lib/formErrors'
import { notify } from '@/shared/lib/notify'

const ROLES_KEY = ['admin', 'roles']

type Dialog = { kind: 'add' } | { kind: 'delete'; role: RoleAccess }

const sameSet = (a: PermissionKey[], b: PermissionKey[]) => a.length === b.length && a.every((key) => b.includes(key))

export function RolesPage() {
  const queryClient = useQueryClient()
  const { user, refreshUser } = useAuth()
  // Only roles with unsaved edits have a draft: the full list of permissions that role should end up with.
  const [drafts, setDrafts] = useState<Record<string, PermissionKey[]>>({})
  const [roleErrors, setRoleErrors] = useState<Record<string, string>>({})
  const [formError, setFormError] = useState<string | null>(null)
  const [dialog, setDialog] = useState<Dialog | null>(null)
  // Which role the detail card shows, by name. Purely view state: choosing another role never touches the drafts. Null means the first role.
  const [selected, setSelected] = useState<string | null>(null)
  const opener = useRef<HTMLElement | null>(null)

  const matrix = useQuery({ queryKey: ROLES_KEY, queryFn: rolesApi.roles })

  const granted = (role: RoleAccess) => drafts[role.name] ?? role.permissions
  const roleChanged = (role: RoleAccess) => drafts[role.name] !== undefined && !sameSet(drafts[role.name], role.permissions)
  const cellChanged = (role: RoleAccess, key: PermissionKey) =>
    drafts[role.name] !== undefined && drafts[role.name].includes(key) !== role.permissions.includes(key)

  const changedRoles = (matrix.data?.roles ?? []).filter((role) => !role.locked && roleChanged(role))

  const save = useMutation({
    mutationFn: (roles: RoleUpdate[]) => rolesApi.updateRoles(roles),
    onSuccess: (updated, sent) => {
      queryClient.setQueryData<RolesMatrix>(ROLES_KEY, updated)
      setDrafts({})
      setRoleErrors({})
      setFormError(null)
      notify.success(`Saved ${plural(sent.length, 'role', 'roles')}.`)
      // The menu follows the signed-in user's own grants, so re-read them when one of their roles changed.
      if (user && sent.some((role) => user.roles.includes(role.name))) void refreshUser()
    },
    onError: (error, sent) => {
      if (error instanceof ApiError && error.status === 409) {
        // Another administrator saved first. Keep the edits on screen, but bring in what is stored now so the marks show the real
        // differences and a retry does not blindly overwrite their change.
        setRoleErrors({})
        setFormError('Someone else changed roles. Review and save again.')
        void queryClient.refetchQueries({ queryKey: ROLES_KEY })
        return
      }
      // The server reports errors by position in the request, which is the list of changed roles we sent.
      const keys = sent.flatMap((_, index) => [`roles[${index}].name`, `roles[${index}].permissions`])
      const { fieldErrors, formMessage } = splitErrors(error, keys, 'Could not save the roles. Please try again.')
      const next: Record<string, string> = {}
      sent.forEach((role, index) => {
        const message = firstError(fieldErrors, `roles[${index}].name`) ?? firstError(fieldErrors, `roles[${index}].permissions`)
        if (message) next[role.name] = message
      })
      setRoleErrors(next)
      setFormError(formMessage)
      // Only the selected role's checkboxes are on screen, so show a role that failed unless the selected one already did.
      const failed = sent.find((role) => next[role.name])
      if (failed) setSelected((current) => (current && next[current] ? current : failed.name))
    },
  })
  const saving = save.isPending

  function toggle(role: RoleAccess, permissions: PermissionInfo[], key: PermissionKey, checked: boolean) {
    const permission = permissions.find((p) => p.key === key)
    if (role.locked || saving || !permission || isReserved(role, permission)) return
    const wanted = granted(role).filter((k) => k !== key).concat(checked ? [key] : [])
    // Registry order, so the draft compares and saves the same way whatever order the boxes were ticked in.
    const next = permissions.map((p) => p.key).filter((k) => wanted.includes(k))
    setDrafts((current) => {
      const rest = { ...current }
      if (sameSet(next, role.permissions)) delete rest[role.name]
      else rest[role.name] = next
      return rest
    })
    setRoleErrors((current) => {
      const rest = { ...current }
      delete rest[role.name]
      return rest
    })
    setFormError(null)
  }

  function discard() {
    setDrafts({})
    setRoleErrors({})
    setFormError(null)
  }

  function onSubmit(event: FormEvent) {
    event.preventDefault()
    if (saving || changedRoles.length === 0) return
    setFormError(null)
    setRoleErrors({})
    save.mutate(changedRoles.map((role) => ({ name: role.name, permissions: drafts[role.name] })))
  }

  const dirty = changedRoles.length > 0
  const data = matrix.data
  // The selected role, or the first when none is chosen or the chosen one is gone.
  const selectedRole = data?.roles.find((role) => role.name === selected) ?? data?.roles[0]
  /** The role a create just produced: the one name the list did not have before. */
  const newRoleName = (updated: RolesMatrix) => updated.roles.find((role) => !data?.roles.some((old) => old.name === role.name))?.name

  /** Add and delete apply at once and drafts are keyed by role name, so they wait until nothing is unsaved. */
  const canChangeRoles = !dirty && !saving

  function openDialog(next: Dialog, event: { currentTarget: HTMLElement }) {
    opener.current = event.currentTarget
    setDialog(next)
  }

  /** `select`: the role to show next. Left out, the first role is shown. */
  function onRolesChanged(updated: RolesMatrix, message: string, select?: string) {
    queryClient.setQueryData<RolesMatrix>(ROLES_KEY, updated)
    setSelected(select ?? null)
    setDialog(null)
    setRoleErrors({})
    notify.success(message)
    // The Users forms offer the roles this page lists.
    void queryClient.invalidateQueries({ queryKey: ['admin', 'users'] })
  }

  return (
    <div className="stack">
      <div className="row row--between">
        <h1>Roles</h1>
        {data && (
          <button
            type="button"
            className="btn btn-primary"
            onClick={(event) => openDialog({ kind: 'add' }, event)}
            disabled={!canChangeRoles}
            aria-describedby={canChangeRoles ? undefined : ACTIONS_HINT_ID}
          >
            Add role
          </button>
        )}
      </div>
      <p className="muted">
        Choose which modules each role can open. Changes apply immediately. SuperAdmin always has full access and cannot be
        changed.
      </p>

      <FirstLoad pending={matrix.isPending} label="Loading roles…" shapes={<RolesShapes />}>
        {matrix.isError && (
          <div role="alert" className="alert alert--error">
            Could not load roles. Please try again.
          </div>
        )}

        {data && (
          <form className="stack" onSubmit={onSubmit} noValidate>
            <div className="row row--actions">
              <button type="button" className="btn" onClick={discard} disabled={!dirty || saving}>
                Discard
              </button>
              <button type="submit" className="btn btn-primary" disabled={!dirty || saving}>
                Save
              </button>
            </div>
            {dirty && (
              <p className="muted" id={ACTIONS_HINT_ID}>
                Save or discard your changes before adding or deleting roles.
              </p>
            )}

            {formError && (
              <div role="alert" className="alert alert--error">
                {formError}
              </div>
            )}
            {Object.keys(roleErrors).length > 0 && (
              <ul className="roles-errors" aria-label="Role errors">
                {data.roles.map((role, index) =>
                  roleErrors[role.name] ? (
                    <li key={role.name} id={errorId(index)} className="field-error">
                      {role.name}: {roleErrors[role.name]}
                    </li>
                  ) : null,
                )}
              </ul>
            )}

            {selectedRole && (
              <div className="roles-layout">
                <RoleList data={data} selected={selectedRole.name} granted={granted} roleChanged={roleChanged} onSelect={setSelected} />
                <RoleDetail
                  role={selectedRole}
                  index={data.roles.indexOf(selectedRole)}
                  permissions={data.permissions}
                  granted={granted(selectedRole)}
                  changed={roleChanged(selectedRole)}
                  cellChanged={(key) => cellChanged(selectedRole, key)}
                  error={roleErrors[selectedRole.name]}
                  onToggle={(role, key, checked) => toggle(role, data.permissions, key, checked)}
                  canChange={canChangeRoles}
                  onDelete={(role, event) => openDialog({ kind: 'delete', role }, event)}
                />
              </div>
            )}
          </form>
        )}
      </FirstLoad>

      <Presence>
        {dialog?.kind === 'add' && (
          <AddRoleModal
            returnFocusTo={opener}
            onClose={() => setDialog(null)}
            onSaved={(updated) => onRolesChanged(updated, 'Role added.', newRoleName(updated))}
          />
        )}
      </Presence>
      <Presence>
        {dialog?.kind === 'delete' && (
          <DeleteRoleModal
            key={dialog.role.name}
            role={dialog.role}
            returnFocusTo={opener}
            onClose={() => setDialog(null)}
            onDeleted={(updated) => onRolesChanged(updated, 'Role deleted.')}
          />
        )}
      </Presence>
    </div>
  )
}
