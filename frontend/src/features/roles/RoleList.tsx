import { useEffect, useRef } from 'react'
import type { PermissionKey } from '@/features/auth'
import { isTicked, usersLabel } from './roleHelpers'
import type { RoleAccess, RolesMatrix } from './types'

interface RoleListProps {
  data: RolesMatrix
  selected: string
  granted: (role: RoleAccess) => PermissionKey[]
  roleChanged: (role: RoleAccess) => boolean
  onSelect: (name: string) => void
}

/**
 * The left card: one button per role. The list scrolls inside the card (see .roles-list in global.css), so many roles never
 * lengthen the page. It holds focusable buttons, so it needs no tabindex to be reachable by keyboard.
 */
export function RoleList({ data, selected, granted, roleChanged, onSelect }: RoleListProps) {
  const current = useRef<HTMLButtonElement>(null)
  const first = useRef(true)

  // A role added or deleted off-screen is brought into view inside the list. Skipped on mount so loading never scrolls the page.
  useEffect(() => {
    if (first.current) {
      first.current = false
      return
    }
    current.current?.scrollIntoView?.({ block: 'nearest' })
  }, [selected])

  return (
    <div className="card roles-panel roles-list-card">
      <ul className="roles-list" aria-label="Roles">
        {data.roles.map((role) => {
          const isSelected = role.name === selected
          const ticked = data.permissions.filter((permission) => isTicked(role, permission, granted(role))).length
          return (
            <li key={role.name}>
              <button
                type="button"
                ref={isSelected ? current : undefined}
                className="roles-item"
                aria-current={isSelected ? 'true' : undefined}
                onClick={() => onSelect(role.name)}
              >
                <span className="roles-item__head">
                  <span className="roles-role-name">{role.name}</span>
                  {roleChanged(role) && (
                    <span className="roles-dot" title="Unsaved changes">
                      <span className="sr-only">Unsaved changes</span>
                    </span>
                  )}
                </span>
                <span className="roles-item__summary">
                  {usersLabel(role.userCount)} · {ticked} of {data.permissions.length} modules
                </span>
              </button>
            </li>
          )
        })}
      </ul>
    </div>
  )
}
