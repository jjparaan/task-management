import { nextSort, type Sort, type SortColumn } from '@/shared/lib/sorting'
import { useMediaQuery, WIDE_TABLE } from '@/shared/lib/useMediaQuery'

interface Props<K extends string> {
  column: SortColumn<K>
  sort: Sort<K> | null
  onSort: (sort: Sort<K>) => void
}

/**
 * A column header that sorts its table: click it to sort by the column, again to reverse. On a phone the tables turn into cards and
 * hide their header row, so it is plain text there (no invisible tab stop); give such a table a `SortSelect` with `phoneOnly`.
 */
export function SortableHeader<K extends string>({ column, sort, onSort }: Props<K>) {
  const wide = useMediaQuery(WIDE_TABLE)
  const dir = sort?.by === column.key ? sort.dir : undefined
  return (
    <th
      role="columnheader"
      scope="col"
      className={column.className ? `sort-header ${column.className}` : 'sort-header'}
      aria-sort={dir && (dir === 'asc' ? 'ascending' : 'descending')}
    >
      {wide ? (
        <button type="button" className="sort-button" onClick={() => onSort(nextSort(sort, column.key))}>
          {column.label}
          <svg className="sort-button__arrows" viewBox="0 0 10 16" width="10" height="16" aria-hidden="true" focusable="false">
            <path d="M5 1 9 6.5H1z" fill="currentColor" opacity={dir === 'asc' ? 1 : dir ? 0 : 0.35} />
            <path d="M5 15 1 9.5h8z" fill="currentColor" opacity={dir === 'desc' ? 1 : dir ? 0 : 0.35} />
          </svg>
        </button>
      ) : (
        column.label
      )}
    </th>
  )
}
