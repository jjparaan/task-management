/** What a list is sorted by. `by` is a column key; for a server-paged list it is the name the API accepts. */
export interface Sort<K extends string = string> {
  by: K
  dir: 'asc' | 'desc'
}

export interface SortColumn<K extends string = string> {
  key: K
  label: string
  /** Class names of the header cell. */
  className?: string
}

/** What clicking a column does: sort by it, ascending first; click it again and the order reverses. */
export const nextSort = <K extends string>(current: Sort<K> | null, by: K): Sort<K> => ({
  by,
  dir: current?.by === by && current.dir === 'asc' ? 'desc' : 'asc',
})

/** The query parameters of a server-paged list; none while it is in its own order. */
export const sortParams = (sort: Sort, initial: Sort): { sort?: string; dir?: string } =>
  sort.by === initial.by && sort.dir === initial.dir ? {} : { sort: sort.by, dir: sort.dir }

type SortValue = string | number | null | undefined

const isBlank = (value: SortValue) => value === null || value === undefined || value === ''

function compare(a: SortValue, b: SortValue): number {
  if (typeof a === 'number' && typeof b === 'number') return a - b
  return String(a).localeCompare(String(b), undefined, { sensitivity: 'base', numeric: true })
}

/**
 * A sorted copy of a fully loaded list. `values` says what each column sorts by; its second argument is the row's place in `rows`,
 * for a column whose order is the server's own. Text ignores case, blanks come last either way, and equal rows keep their order.
 */
export function sortRows<T, K extends string>(
  rows: readonly T[],
  sort: Sort<K> | null,
  values: Record<K, (row: T, index: number) => SortValue>,
): T[] {
  if (!sort) return [...rows]
  const sign = sort.dir === 'asc' ? 1 : -1
  return rows
    .map((row, index) => ({ row, value: values[sort.by](row, index) }))
    .sort((a, b) => {
      const blankA = isBlank(a.value)
      const blankB = isBlank(b.value)
      if (blankA || blankB) return Number(blankA) - Number(blankB)
      return sign * compare(a.value, b.value)
    })
    .map(({ row }) => row)
}
