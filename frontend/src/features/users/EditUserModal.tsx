import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useRef, useState } from 'react'
import type { FormEvent, RefObject } from 'react'
import { usersApi } from './api'
import { describeFailure } from './failure'
import type { User } from './types'
import { ApiError } from '@/shared/api/client'
import { ConfirmAssignmentsModal } from '@/shared/components/ConfirmAssignmentsModal'
import { Field, firstError } from '@/shared/components/Field'
import { Modal } from '@/shared/components/Modal'
import { notify } from '@/shared/lib/notify'

const detailKeys = ['fullName', 'role', 'isActive']
const passwordKeys = ['newPassword']

interface EditUserModalProps {
  user: User
  returnFocusTo: RefObject<HTMLElement | null>
  onClose: () => void
  /** Called after a successful save; the page refreshes the list and closes the dialog. */
  onSaved: () => void
}

/** Edit an account (name, role, active) and, in a clearly separate section, reset its password. */
export function EditUserModal({ user, returnFocusTo, onClose, onSaved }: EditUserModalProps) {
  const queryClient = useQueryClient()
  const [fullName, setFullName] = useState(user.fullName)
  const [role, setRole] = useState<string>(user.roles[0] ?? '')
  const roles = useQuery({ queryKey: ['admin', 'users', 'roles'], queryFn: usersApi.assignableRoles })
  const [isActive, setIsActive] = useState(user.isActive)
  const [errors, setErrors] = useState<Record<string, string[]>>({})
  const [formError, setFormError] = useState<string | null>(null)

  const [newPassword, setNewPassword] = useState('')
  const [passwordErrors, setPasswordErrors] = useState<Record<string, string[]>>({})
  const [passwordFormError, setPasswordFormError] = useState<string | null>(null)

  // A refused or vanished account means the list on screen is stale: refetch it while the message stays up.
  const refreshIfStale = (error: unknown) => {
    const status = (error as { status?: number } | null)?.status
    if (status === 403 || status === 404) void queryClient.invalidateQueries({ queryKey: ['admin', 'users'] })
  }

  // Switching off someone who is assigned on later days removes those days: the server asks first.
  const [question, setQuestion] = useState<ApiError | null>(null)

  const save = useMutation({
    mutationFn: (confirm: boolean) => usersApi.updateUser(user.id, { fullName: fullName.trim(), role, isActive, confirm }),
    onSuccess: onSaved,
    onError: (error) => {
      if (error instanceof ApiError && error.confirmDates) return setQuestion(error)
      setQuestion(null)
      const { fieldErrors, formMessage } = describeFailure(error, detailKeys, 'Could not save the changes.')
      setErrors(fieldErrors)
      setFormError(formMessage)
      refreshIfStale(error)
    },
  })

  const reset = useMutation({
    mutationFn: () => usersApi.resetPassword(user.id, newPassword),
    // The new password must not linger in react-query state: drop the mutation once it settles and nothing observes it.
    gcTime: 0,
    onSuccess: () => {
      setNewPassword('')
      setPasswordErrors({})
      setPasswordFormError(null)
      notify.success('Password reset. Share it with the user securely; their current sign-in has been ended.')
    },
    onError: (error) => {
      const { fieldErrors, formMessage } = describeFailure(error, passwordKeys, 'Could not reset the password.')
      setPasswordErrors(fieldErrors)
      setPasswordFormError(formMessage)
      refreshIfStale(error)
    },
  })

  // The list was fetched before the dialog opened; once unlocked here the notice goes away without waiting for a refetch.
  const [locked, setLocked] = useState(user.isLocked)
  const [unlockFormError, setUnlockFormError] = useState<string | null>(null)

  const unlock = useMutation({
    mutationFn: () => usersApi.unlockUser(user.id),
    onSuccess: () => {
      setLocked(false)
      setUnlockFormError(null)
      notify.success('Account unlocked. They can sign in again.')
      void queryClient.invalidateQueries({ queryKey: ['admin', 'users'] })
    },
    onError: (error) => {
      setUnlockFormError(describeFailure(error, [], 'Could not unlock the account.').formMessage)
      refreshIfStale(error)
    },
  })

  const busy = save.isPending || reset.isPending || unlock.isPending

  // The Unlock button disappears with the notice, so move focus to the dialog's heading instead of losing it to the page.
  const heading = useRef<HTMLHeadingElement>(null)
  useEffect(() => {
    if (!locked && user.isLocked) heading.current?.focus()
  }, [locked, user.isLocked])

  function onSubmit(event: FormEvent) {
    event.preventDefault()
    setErrors({})
    setFormError(null)
    save.mutate(false)
  }

  function onResetSubmit(event: FormEvent) {
    event.preventDefault()
    setPasswordErrors({})
    setPasswordFormError(null)
    // Release the request (it holds the password) as soon as it settles.
    reset.mutate(undefined, { onSettled: () => reset.reset() })
  }

  if (question) {
    return (
      <ConfirmAssignmentsModal
        title={`Deactivate ${user.fullName}?`}
        message={question.message}
        dates={question.confirmDates ?? []}
        action={`Deactivate ${user.fullName}`}
        busy={save.isPending}
        onConfirm={() => save.mutate(true)}
        onClose={() => setQuestion(null)}
      />
    )
  }

  return (
    <Modal labelledBy="edit-user-heading" returnFocusTo={returnFocusTo} onClose={() => !busy && onClose()}>
      <div className="stack">
        <div>
          <h2 id="edit-user-heading" ref={heading} tabIndex={-1}>Edit {user.fullName}</h2>
          <p className="muted">{user.username}</p>
        </div>

        {locked && (
          <section className="alert alert--error stack user-lock" aria-labelledby="locked-heading">
            <h3 id="locked-heading">Account locked</h3>
            <p>Locked after 3 failed sign-in attempts in a row. {user.canUnlock ? 'They cannot sign in until you unlock the account.' : 'Only a SuperAdmin can unlock it.'}</p>
            {unlockFormError && <p role="alert">{unlockFormError}</p>}
            {user.canUnlock && (
              <div>
                <button type="button" className="btn" onClick={() => unlock.mutate()} disabled={busy}>
                  Unlock account
                </button>
              </div>
            )}
          </section>
        )}

        <form className="stack" onSubmit={onSubmit} noValidate>
          {formError && (
            <div role="alert" className="alert alert--error">
              {formError}
            </div>
          )}
          <Field id="editUserFullName" label="Full name" error={firstError(errors, 'fullName')}>
            <input id="editUserFullName" autoComplete="off" value={fullName} onChange={(event) => setFullName(event.target.value)} />
          </Field>
          <Field id="editUserRole" label="Role" error={firstError(errors, 'role')}>
            <select id="editUserRole" value={role} onChange={(event) => setRole(event.target.value)}>
              {(roles.data?.includes(role) ? roles.data : [role, ...(roles.data ?? [])]).map((name) => (
                <option key={name} value={name}>
                  {name}
                </option>
              ))}
            </select>
          </Field>
          <div className="field">
            <div className="check-row">
              <input
                id="editUserActive"
                type="checkbox"
                checked={isActive}
                aria-describedby={['editUserActive-hint', firstError(errors, 'isActive') && 'editUserActive-error'].filter(Boolean).join(' ')}
                onChange={(event) => setIsActive(event.target.checked)}
              />
              <label htmlFor="editUserActive">Active</label>
            </div>
            <span id="editUserActive-hint" className="field-hint">
              Account can sign in. Unticking it signs the person out and they cannot sign in again until the account is reactivated.
            </span>
            {firstError(errors, 'isActive') && (
              <span id="editUserActive-error" className="field-error">
                {firstError(errors, 'isActive')}
              </span>
            )}
          </div>
          <div className="row row--end">
            <button type="button" className="btn" onClick={onClose} disabled={busy}>
              Cancel
            </button>
            <button type="submit" className="btn btn-primary" disabled={busy}>
              Save
            </button>
          </div>
        </form>

        <form className="user-reset stack" onSubmit={onResetSubmit} aria-labelledby="reset-password-heading" noValidate>
          <h3 id="reset-password-heading">Reset password</h3>
          {passwordFormError && (
            <div role="alert" className="alert alert--error">
              {passwordFormError}
            </div>
          )}
          <Field id="editUserNewPassword" label="New password" error={firstError(passwordErrors, 'newPassword')}>
            <input
              id="editUserNewPassword"
              type="password"
              autoComplete="new-password"
              value={newPassword}
              onChange={(event) => setNewPassword(event.target.value)}
            />
          </Field>
          <div className="row row--end">
            <button type="submit" className="btn" disabled={busy || newPassword === ''}>
              Reset password
            </button>
          </div>
        </form>
      </div>
    </Modal>
  )
}
