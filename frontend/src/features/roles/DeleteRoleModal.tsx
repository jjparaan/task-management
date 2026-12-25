import { useMutation } from '@tanstack/react-query'
import { useState } from 'react'
import type { RefObject } from 'react'
import { rolesApi } from './api'
import type { RoleAccess, RolesMatrix } from './types'
import { ApiError } from '@/shared/api/client'
import { Modal } from '@/shared/components/Modal'

interface DeleteRoleModalProps {
  role: RoleAccess
  returnFocusTo: RefObject<HTMLElement | null>
  onClose: () => void
  onDeleted: (matrix: RolesMatrix) => void
}

/** Same wording as the server's refusal, so the dialog and a stale-count 409 read alike. */
const inUseMessage = (accounts: number) =>
  accounts === 1 ? '1 account still has this role. Move it first.' : `${accounts} accounts still have this role. Move them first.`

/** Confirms deleting a custom role. A role that still has accounts cannot be deleted. */
export function DeleteRoleModal({ role, returnFocusTo, onClose, onDeleted }: DeleteRoleModalProps) {
  const inUse = role.userCount > 0
  const [error, setError] = useState<string | null>(null)

  const remove = useMutation({
    mutationFn: () => rolesApi.deleteRole(role.name),
    onSuccess: onDeleted,
    onError: (failure) =>
      setError(failure instanceof ApiError && failure.message ? failure.message : 'Could not delete the role. Please try again.'),
  })

  return (
    <Modal labelledBy="delete-role-heading" returnFocusTo={returnFocusTo} onClose={() => !remove.isPending && onClose()}>
      <div className="stack">
        <h2 id="delete-role-heading">Delete {role.name}?</h2>
        {inUse ? (
          <p>{inUseMessage(role.userCount)}</p>
        ) : (
          <p>This removes the role and the modules it holds. It cannot be undone.</p>
        )}
        {error && (
          <div role="alert" className="alert alert--error">
            {error}
          </div>
        )}
        <div className="row row--actions">
          <button type="button" className="btn" onClick={onClose} disabled={remove.isPending}>
            Cancel
          </button>
          <button
            type="button"
            className="btn btn-primary"
            onClick={() => {
              setError(null)
              remove.mutate()
            }}
            disabled={inUse || remove.isPending}
          >
            Delete role
          </button>
        </div>
      </div>
    </Modal>
  )
}
