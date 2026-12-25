import { Field } from './Field'
import type { Sort, SortColumn } from '@/shared/lib/sorting'
import { useMediaQuery, WIDE_TABLE } from '@/shared/lib/useMediaQuery'

interface Props<K extends string> {
  id: string
  columns: SortColumn<K>[]
  sort: Sort<K> | null
  onSort: (sort: Sort<K>) => void
  /** For a list whose table has `SortableHeader`s: show the dropdown only where the header row is hidden. */
  phoneOnly?: boolean
}

/** A "Sort by" dropdown, for a list of cards and for a table that becomes cards on a phone. */
export function SortSelect<K extends string>({ id, columns, sort, onSort, phoneOnly = false }: Props<K>) {
  const wide = useMediaQuery(WIDE_TABLE)
  if (phoneOnly && wide) return null
  const options = columns.flatMap(({ key, label }) => [
    { sort: { by: key, dir: 'asc' as const }, value: `${key}-asc`, label: `${label}, ascending` },
    { sort: { by: key, dir: 'desc' as const }, value: `${key}-desc`, label: `${label}, descending` },
  ])
  return (
    <Field id={id} label="Sort by" className="filters__select">
      <select
        id={id}
        value={sort ? `${sort.by}-${sort.dir}` : ''}
        onChange={(event) => {
          const chosen = options.find((option) => option.value === event.target.value)
          if (chosen) onSort(chosen.sort)
        }}
      >
        {!sort && (
          <option value="" disabled>
            Choose a column
          </option>
        )}
        {options.map((option) => (
          <option key={option.value} value={option.value}>
            {option.label}
          </option>
        ))}
      </select>
    </Field>
  )
}
