import { DatePicker } from '@/shared/components/DatePicker'
import { firstError } from '@/shared/components/Field'

interface Props {
  /** Starts the ids of the two fields. */
  id: string
  from: string
  to: string
  onChange: (from: string, to: string) => void
  errors: Record<string, string[]>
  min?: string
  max: string
  today: string
  /** The day whose month opens while nothing is chosen. */
  openOn?: string
}

/** The first and last day someone is off. One day is the usual case, so To follows From until it is changed. */
export function OffDates({ id, from, to, onChange, errors, min, max, today, openOn }: Props) {
  const field = (key: 'from' | 'to', label: string, value: string, change: (day: string) => void, earliest?: string) => {
    const error = firstError(errors, key)
    return (
      <div className="field">
        <label id={`${id}-${key}-label`} htmlFor={`${id}-${key}`}>
          {label}
        </label>
        <DatePicker
          id={`${id}-${key}`}
          labelId={`${id}-${key}-label`}
          value={value}
          min={earliest}
          max={max}
          today={today}
          openOn={from || openOn}
          onChange={change}
        />
        {error && (
          <span className="field-error" role="alert">
            {error}
          </span>
        )}
      </div>
    )
  }

  return (
    <div className="date-range">
      {field('from', 'From', from, (day) => onChange(day, to === from || to < day ? day : to), min)}
      {field('to', 'To', to, (day) => onChange(from || day, day), from || min)}
    </div>
  )
}
