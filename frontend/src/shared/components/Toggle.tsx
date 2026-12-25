interface ToggleProps {
  id: string
  label: string
  checked: boolean
  onChange: (checked: boolean) => void
  disabled?: boolean
  /** Helper text under the switch, linked to it with aria-describedby (together with the error when there is one). */
  hint?: string
  error?: string
}

/**
 * An on/off choice ("Active", "Include weekends"). A real checkbox underneath, announced as a switch.
 * To tick several items from a list, use plain checkboxes instead: a column of switches is hard to scan.
 */
export function Toggle({ id, label, checked, onChange, disabled, hint, error }: ToggleProps) {
  const describedBy = [hint && `${id}-hint`, error && `${id}-error`].filter(Boolean).join(' ')
  return (
    <div className="field">
      <div className="toggle">
        <input
          id={id}
          type="checkbox"
          role="switch"
          checked={checked}
          disabled={disabled}
          aria-invalid={error ? true : undefined}
          aria-describedby={describedBy || undefined}
          onChange={(event) => onChange(event.target.checked)}
        />
        <label htmlFor={id}>{label}</label>
      </div>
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
