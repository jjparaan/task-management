import { useState } from 'react'
import type { Calendar, Plan } from './types'
import { SortableHeader } from '@/shared/components/SortableHeader'
import { SortSelect } from '@/shared/components/SortSelect'
import { sortRows, type Sort, type SortColumn } from '@/shared/lib/sorting'

type SortKey = 'name' | 'days' | 'special'

interface Row {
  id: string
  name: string
  days: number
  /** The total before the plan on screen, when it changes it. */
  before: number | null
  special: number
}

const columns: SortColumn<SortKey>[] = [
  { key: 'name', label: 'Name' },
  { key: 'days', label: 'Days' },
  { key: 'special', label: 'Weekends and holidays' },
]
const sortValues: Record<SortKey, (row: Row) => string | number> = { name: (r) => r.name, days: (r) => r.days, special: (r) => r.special }

/** Everyone's total for the month; while a plan is previewed, what it would become. */
export function TotalsTable({ calendar, meId, preview }: { calendar: Calendar; meId: string | undefined; preview: Plan | null }) {
  const [sort, setSort] = useState<Sort<SortKey>>({ by: 'name', dir: 'asc' })
  const planned = new Map(preview?.totals.map((total) => [total.userId, total]))
  const rows: Row[] = calendar.members.map((member) => {
    const total = planned.get(member.userId)
    return {
      id: member.userId,
      name: member.name,
      days: total?.days ?? member.days,
      before: total && total.days !== member.days ? member.days : null,
      special: total?.specialDays ?? member.specialDays,
    }
  })
  if (rows.length === 0) return null

  return (
    <section className="stack cal-totals" aria-labelledby="totals-heading">
      <h2 id="totals-heading">{preview ? 'Days per person with this plan' : 'Days per person'}</h2>
      <SortSelect id="totals-sort" columns={columns} sort={sort} onSort={setSort} phoneOnly />
      <table className="data-table" aria-labelledby="totals-heading">
        <thead>
          <tr>
            {columns.map((column) => (
              <SortableHeader key={column.key} column={column} sort={sort} onSort={setSort} />
            ))}
          </tr>
        </thead>
        <tbody>
          {sortRows(rows, sort, sortValues).map((row) => (
            <tr key={row.id}>
              <th scope="row" data-label="Name">
                {row.name} {row.id === meId && <span className="cal-tag">You</span>}
              </th>
              <td data-label="Days">
                {row.days}
                {row.before !== null && <span className="muted"> (was {row.before})</span>}
              </td>
              <td data-label="Weekends and holidays">{row.special}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </section>
  )
}
