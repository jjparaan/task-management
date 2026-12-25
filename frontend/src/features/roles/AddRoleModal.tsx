import { useMutation } from '@tanstack/react-query'
import { useState } from 'react'
import type { FormEvent, RefObject } from 'react'
import { rolesApi } from './api'
import type { RolesMatrix } from './types'
import { ApiError } from '@/shared/api/client'
import { Field, firstError } from '@/shared/components/Field'
import { Modal } from '@/shared/components/Modal'

interface AddRoleModalProps {
  returnFocusTo: RefObject<HTMLElement | null>
  onClose: () => void
  onSaved: (matrix: RolesMatrix) => void
}

const fallbackMessage = 'Could not save the role. Please try again.'

/** The "Add a role" dialog: one name field, validated by the server. */
export function AddRoleModal({ returnFocusTo, onClose, onSaved }: AddRoleModalProps) {
  const [name, setName] = useState('')
  const [errors, setErrors] = useState<Record<string, string[]>>({})
  const [formError, setFormError] = useState<string | null>(null)

  const mutation = useMutation({
    mutationFn: (value: string) => rolesApi.createRole(value),
    onSuccess: onSaved,
    onError: (error) => {
      if (error instanceof ApiError && error.status === 400 && firstError(error.errors, 'name')) {
        setErrors(error.errors)
        setFormError(null)
        return
      }
      setErrors({})
      setFormError(error instanceof ApiError && error.message ? error.message : fallbackMessage)
    },
  })

  function onSubmit(event: FormEvent) {
    event.preventDefault()
    setErrors({})
    setFormError(null)
    mutation.mutate(name.trim())
  }

  return (
    <Modal labelledBy="role-name-heading" returnFocusTo={returnFocusTo} onClose={() => !mutation.isPending && onClose()}>
      <form className="stack" onSubmit={onSubmit} noValidate>
        <h2 id="role-name-heading">Add a role</h2>
        {formError && (
          <div role="alert" className="alert alert--error">
            {formError}
          </div>
        )}
        <Field
          id="roleName"
          label="Role name"
          hint="2 to 40 characters: letters, digits, spaces and hyphens."
          error={firstError(errors, 'name')}
        >
          <input id="roleName" autoComplete="off" spellCheck={false} value={name} onChange={(event) => setName(event.target.value)} />
        </Field>
        <div className="row row--actions">
          <button type="button" className="btn" onClick={onClose} disabled={mutation.isPending}>
            Cancel
          </button>
          <button type="submit" className="btn btn-primary" disabled={mutation.isPending}>
            Add role
          </button>
        </div>
      </form>
    </Modal>
  )
}
