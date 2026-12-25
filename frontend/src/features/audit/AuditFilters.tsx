import type { ReactNode } from 'react'
import { areaLabel } from './areas'
import type { AuditFilters as AuditFilterOptions } from './types'
import { DatePicker } from '@/shared/components/DatePicker'
import { Field } from '@/shared/components/Field'
import { FilterBar, TextFilter } from '@/shared/components/FilterBar'
import { todayInManila } from '@/shared/lib/format'

export interface AuditFilterValues {
  from: string
  to: string
  role: string
  actorId: string
  area: string
}

interface Props {
  values: AuditFilterValues
  search: string
  options: AuditFilterOptions | undefined
  onChange: (patch: Partial<AuditFilterValues>) => void
  onSearch: (text: string) => void
  /** Anything more for the end of the bar (the phone's Sort by). */
  children?: ReactNode
}

const sameRole = (a: string, b: string) => a.toLowerCase() === b.toLowerCase()

/**
 * The filter bar of the Audit log: a day range, a role, a user, an area and a search box. Controlled by the page. Role and user
 * narrow each other: picking a role leaves only the users who hold it, and picking a user leaves only the roles that user holds;
 * a role dropdown that has a user chosen offers only that user's roles, so a pick can never contradict the other. Both keep an "All" choice.
 */
export function AuditFilters({ values, search, options, onChange, onSearch, children }: Props) {
  const today = todayInManila()
  const dateField = (key: 'from' | 'to', label: string, min?: string, max?: string) => (
    <div className={`field filters__date${key === 'to' ? ' filters__date--end' : ''}`}>
      <label id={`audit-${key}-label`} htmlFor={`audit-${key}`}>
        {label}
      </label>
      <div className="filters__date-control">
        <DatePicker
          id={`audit-${key}`}
          labelId={`audit-${key}-label`}
          value={values[key]}
          min={min}
          max={max}
          today={today}
          onChange={(day) => onChange({ [key]: day })}
        />
        {values[key] && (
          <button type="button" className="btn filters__clear" aria-label={`Clear ${label}`} title="Clear" onClick={() => onChange({ [key]: '' })}>
            <svg viewBox="0 0 24 24" width="16" height="16" aria-hidden="true" focusable="false">
              <path d="M6 6l12 12M18 6L6 18" stroke="currentColor" strokeWidth="2.5" strokeLinecap="round" fill="none" />
            </svg>
          </button>
        )}
      </div>
    </div>
  )

  const actors = options?.actors ?? []
  const picked = actors.find((actor) => actor.id === values.actorId)
  const roleOptions = picked ? picked.roles : (options?.roles ?? [])
  const userOptions = values.role ? actors.filter((actor) => actor.roles.some((role) => sameRole(role, values.role))) : actors

  return (
    <FilterBar label="Filter the audit log" className="audit-filters">
      {dateField('from', 'From', undefined, values.to || today)}
      {dateField('to', 'To', values.from || undefined, today)}
      <Field id="audit-role" label="Role" className="filters__select">
        <select id="audit-role" value={values.role} onChange={(event) => onChange({ role: event.target.value })}>
          <option value="">All roles</option>
          {roleOptions.map((role) => (
            <option key={role} value={role}>
              {role}
            </option>
          ))}
        </select>
      </Field>
      <Field id="audit-user" label="User" className="filters__select">
        <select id="audit-user" value={values.actorId} onChange={(event) => onChange({ actorId: event.target.value })}>
          <option value="">All users</option>
          {userOptions.map((actor) => (
            <option key={actor.id} value={actor.id}>
              {actor.name}
            </option>
          ))}
        </select>
      </Field>
      <Field id="audit-area" label="Area" className="filters__select">
        <select id="audit-area" value={values.area} onChange={(event) => onChange({ area: event.target.value })}>
          <option value="">All areas</option>
          {options?.areas.map((area) => (
            <option key={area} value={area}>
              {areaLabel(area)}
            </option>
          ))}
        </select>
      </Field>
      <TextFilter id="audit-search" label="Search the log" placeholder="Summary, item or user" value={search} onChange={onSearch} />
      {children}
    </FilterBar>
  )
}
