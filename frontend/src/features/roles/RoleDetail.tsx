import type { MouseEvent } from 'react'
import type { PermissionKey } from '@/features/auth'
import { ACTIONS_HINT_ID, errorId, isReserved, isTicked, reservedLabel, roleDomId, usersLabel } from './roleHelpers'
import type { PermissionInfo, RoleAccess } from './types'

interface RoleActionsProps {
  role: RoleAccess
  /** Add and delete are enabled only when nothing is unsaved. */
  canChange: boolean
  onDelete: (role: RoleAccess, event: MouseEvent<HTMLElement>) => void
}

/** Delete for a custom role; built-in roles have none. */
function RoleActions({ role, canChange, onDelete }: RoleActionsProps) {
  if (role.builtIn) return null
  // While disabled the unsaved-changes hint says why.
  const describedBy = canChange ? undefined : ACTIONS_HINT_ID
  return (
    <span className="roles-role-actions">
      <button
        type="button"
        className="btn"
        aria-label={`Delete ${role.name}`}
        aria-describedby={describedBy}
        disabled={!canChange}
        onClick={(event) => onDelete(role, event)}
      >
        Delete
      </button>
    </span>
  )
}

interface RoleDetailProps extends Pick<RoleActionsProps, 'canChange' | 'onDelete'> {
  role: RoleAccess
  /** The role's place in the list: ids are built from it, never from the name. */
  index: number
  permissions: PermissionInfo[]
  granted: PermissionKey[]
  /** The role has unsaved edits. */
  changed: boolean
  /** Whether one module's box differs from what is stored. */
  cellChanged: (key: PermissionKey) => boolean
  /** The save error for this role, if the last save failed for it. */
  error: string | undefined
  onToggle: (role: RoleAccess, key: PermissionKey, checked: boolean) => void
}

const TITLE_ID = 'roles-detail-title'

function describe(role: RoleAccess, changed: boolean) {
  const users = usersLabel(role.userCount)
  return changed ? `${users} · unsaved changes` : users
}

/**
 * The right card for the selected role. The header (name, the user count, Delete) stays put; only the module checklist
 * scrolls (.roles-detail__body). That region is given tabindex="0" only when it holds no enabled checkbox (the locked SuperAdmin
 * role), because then nothing inside it can take focus and a keyboard user could not otherwise scroll it.
 */
export function RoleDetail({ role, index, permissions, granted, changed, cellChanged, error, onToggle, canChange, onDelete }: RoleDetailProps) {
  const hasFocusable = !role.locked && permissions.some((permission) => !isReserved(role, permission))
  return (
    <section className="card roles-panel roles-detail" aria-labelledby={TITLE_ID}>
      <header className="roles-detail__head">
        <div>
          <h2 id={TITLE_ID}>{role.name}</h2>
          <p className="muted roles-detail__meta">{describe(role, changed)}</p>
        </div>
        <RoleActions role={role} canChange={canChange} onDelete={onDelete} />
      </header>
      {error && (
        <p className="field-error roles-detail__error">
          Could not save {role.name}: {error}
        </p>
      )}
      <div
        key={role.name}
        className="roles-detail__body"
        role="region"
        aria-label={`Modules for ${role.name}`}
        tabIndex={hasFocusable ? undefined : 0}
      >
        <ul className="roles-checklist">
          {permissions.map((permission) => {
            const id = `${roleDomId(index)}-${permission.key}`
            const reserved = isReserved(role, permission)
            const ticked = isTicked(role, permission, granted)
            const differs = cellChanged(permission.key)
            return (
              <li key={permission.key} className={differs ? 'roles-check roles-check--changed' : 'roles-check'}>
                <input
                  id={id}
                  type="checkbox"
                  aria-label={`${role.name} can access ${permission.label}`}
                  checked={ticked}
                  disabled={role.locked || reserved}
                  title={reserved ? reservedLabel(permission) : undefined}
                  onChange={(event) => onToggle(role, permission.key, event.target.checked)}
                  {...(error
                    ? { 'aria-invalid': true, 'aria-describedby': `${id}-desc ${errorId(index)}` }
                    : { 'aria-describedby': `${id}-desc` })}
                />
                <div className="roles-check__text">
                  <div className="roles-check__head">
                    <label htmlFor={id}>{permission.label}</label>
                    {reserved && <span className="roles-reserved">{reservedLabel(permission)}</span>}
                    {differs && <span className="roles-changed">Changed</span>}
                  </div>
                  <span id={`${id}-desc`} className="roles-module-desc">
                    {permission.description}
                  </span>
                </div>
              </li>
            )
          })}
        </ul>
      </div>
    </section>
  )
}
