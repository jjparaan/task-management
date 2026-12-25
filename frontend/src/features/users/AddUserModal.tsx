import { useMutation, useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import type { FormEvent, RefObject } from 'react'
import { usersApi } from './api'
import type { CreateUserInput } from './types'
import { ApiError } from '@/shared/api/client'
import { Field, firstError } from '@/shared/components/Field'
import { Modal } from '@/shared/components/Modal'

const emptyForm: CreateUserInput = { username: '', fullName: '', password: '', role: '' }
const fieldKeys = ['username', 'fullName', 'password', 'role']
const fallbackMessage = 'Could not add the user.'

interface AddUserModalProps {
  returnFocusTo: RefObject<HTMLElement | null>
  onClose: () => void
  /** Called after the user was created; the page refreshes the list and closes the dialog. */
  onAdded: () => void
}

/** The "Add a user" form, in a dialog opened from the Users page. */
export function AddUserModal({ returnFocusTo, onClose, onAdded }: AddUserModalProps) {
  const [form, setForm] = useState<CreateUserInput>(emptyForm)
  const [errors, setErrors] = useState<Record<string, string[]>>({})
  const [formError, setFormError] = useState<string | null>(null)
  const roles = useQuery({ queryKey: ['admin', 'users', 'roles'], queryFn: usersApi.assignableRoles })
  // Until the person picks one, the role with the least access is the default.
  const role = form.role || (roles.data?.includes('Member') ? 'Member' : roles.data?.[0]) || ''

  const showForm = (message: string) => {
    setErrors({})
    setFormError(message)
  }

  const create = useMutation({
    mutationFn: usersApi.createUser,
    // The request (including the new user's password) must not linger in react-query state after it succeeds:
    // gcTime 0 drops the mutation from the cache once nothing observes it, and reset() releases this observer.
    gcTime: 0,
    onSuccess: () => {
      create.reset()
      onAdded()
    },
    onError: (error) => {
      if (!(error instanceof ApiError)) return showForm(fallbackMessage)
      // Errors for the fields the form shows go under those fields; anything else is a message at the top, so no failure is silent.
      if (error.status === 400 && fieldKeys.some((key) => firstError(error.errors, key))) {
        setErrors(error.errors)
        setFormError(null)
        return
      }
      showForm(Object.values(error.errors).flat()[0] || error.message || fallbackMessage)
    },
  })

  function onSubmit(event: FormEvent) {
    event.preventDefault()
    setErrors({})
    setFormError(null)
    create.mutate({ ...form, role, username: form.username.trim(), fullName: form.fullName.trim() })
  }

  const set = (key: keyof CreateUserInput) => (event: { target: { value: string } }) =>
    setForm((current) => ({ ...current, [key]: event.target.value }))

  return (
    <Modal labelledBy="add-user-heading" returnFocusTo={returnFocusTo} onClose={() => !create.isPending && onClose()}>
      <form className="stack" onSubmit={onSubmit} noValidate>
        <h2 id="add-user-heading">Add a user</h2>
        {formError && (
          <div role="alert" className="alert alert--error">
            {formError}
          </div>
        )}
        <Field id="fullName" label="Full name" error={firstError(errors, 'fullName')}>
          <input id="fullName" autoComplete="off" value={form.fullName} onChange={set('fullName')} />
        </Field>
        <Field id="userUsername" label="Username" error={firstError(errors, 'username')}>
          <input id="userUsername" autoComplete="off" autoCapitalize="none" spellCheck={false} value={form.username} onChange={set('username')} />
        </Field>
        <Field id="userPassword" label="Password" error={firstError(errors, 'password')}>
          <input id="userPassword" type="password" autoComplete="new-password" value={form.password} onChange={set('password')} />
        </Field>
        <Field id="userRole" label="Role" error={firstError(errors, 'role') ?? (roles.isError ? 'Could not load the roles.' : undefined)}>
          <select id="userRole" value={role} onChange={set('role')} disabled={!roles.data}>
            {(roles.data ?? []).map((name) => (
              <option key={name} value={name}>
                {name}
              </option>
            ))}
          </select>
        </Field>
        <div className="row row--actions">
          <button type="button" className="btn" onClick={onClose} disabled={create.isPending}>
            Cancel
          </button>
          <button type="submit" className="btn btn-primary" disabled={create.isPending || !role}>
            Add user
          </button>
        </div>
      </form>
    </Modal>
  )
}
