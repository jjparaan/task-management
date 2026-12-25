import type { ReactNode } from 'react'
import { Field } from './Field'

interface FilterBarProps {
  /** The accessible name of the bar, e.g. "Filter products". */
  label: string
  className?: string
  children: ReactNode
}

/**
 * The filters above an admin list: one light row on a wide screen, wrapping on a narrower one and one field per line on a phone.
 * Put in `TextFilter`, `SelectFilter`, `CheckField`, a `chips` group or a `Field` with a `filters__*` width class.
 */
export function FilterBar({ label, className, children }: FilterBarProps) {
  return (
    <div className={className ? `filters filter-bar ${className}` : 'filters filter-bar'} role="search" aria-label={label}>
      {children}
    </div>
  )
}

interface TextFilterProps {
  id: string
  label: string
  value: string
  onChange: (text: string) => void
  placeholder?: string
}

/** A labelled text box that filters as you type. */
export function TextFilter({ id, label, value, onChange, placeholder }: TextFilterProps) {
  return (
    <Field id={id} label={label} className="filters__search">
      <input
        id={id}
        type="search"
        autoComplete="off"
        spellCheck={false}
        placeholder={placeholder}
        value={value}
        onChange={(event) => onChange(event.target.value)}
      />
    </Field>
  )
}

interface SelectFilterProps {
  id: string
  label: string
  value: string
  onChange: (value: string) => void
  /** The options, the "All" choice first (usually with the value ''). */
  options: { value: string; label: string }[]
}

/** A labelled dropdown, sized for short choices. */
export function SelectFilter({ id, label, value, onChange, options }: SelectFilterProps) {
  return (
    <Field id={id} label={label} className="filters__select filters__select--short">
      <select id={id} value={value} onChange={(event) => onChange(event.target.value)}>
        {options.map((option) => (
          <option key={option.value} value={option.value}>
            {option.label}
          </option>
        ))}
      </select>
    </Field>
  )
}
