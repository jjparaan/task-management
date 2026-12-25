import { cloneElement, isValidElement } from 'react'
import type { ReactElement, ReactNode } from 'react'

export const firstError = (errors: Record<string, string[]>, key: string): string | undefined => errors[key]?.[0]

interface FieldProps {
  id: string
  label: string
  error?: string
  /** Helper text under the control, linked to it with aria-describedby (together with the error when there is one). */
  hint?: string
  children: ReactNode
  /** Extra class names for the wrapper (e.g. a width in a filter bar). */
  className?: string
}

/**
 * A label, a control (pass the input as children, with the same id) and an optional error message.
 * When there is an error the control gets aria-invalid and aria-describedby pointing at the message
 * (plain text linked by description, not role="alert", so several field errors do not each interrupt).
 */
export function Field({ id, label, error, hint, children, className }: FieldProps) {
  const describedBy = [hint && `${id}-hint`, error && `${id}-error`].filter(Boolean).join(' ')
  return (
    <div className={className ? `field ${className}` : 'field'}>
      <label htmlFor={id}>{label}</label>
      {(error || hint) && isValidElement(children)
        ? cloneElement(children as ReactElement<Record<string, unknown>>, {
            ...(error ? { 'aria-invalid': true } : {}),
            'aria-describedby': describedBy,
          })
        : children}
      {hint && (
        <span id={`${id}-hint`} className="field-hint">
          {hint}
        </span>
      )}
      {error && (
        <span id={`${id}-error`} className="field-error">
          {error}
        </span>
      )}
    </div>
  )
}

interface CheckFieldProps {
  id: string
  label: string
  checked: boolean
  onChange: (checked: boolean) => void
  disabled?: boolean
}

export function CheckField({ id, label, checked, onChange, disabled }: CheckFieldProps) {
  return (
    <div className="field field--check">
      <input
        id={id}
        type="checkbox"
        checked={checked}
        disabled={disabled}
        onChange={(event) => onChange(event.target.checked)}
      />
      <label htmlFor={id}>{label}</label>
    </div>
  )
}
