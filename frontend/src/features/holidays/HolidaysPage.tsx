import { keepPreviousData, useQuery, useQueryClient } from '@tanstack/react-query'
import { useRef, useState } from 'react'
import { HOLIDAYS_KEY, holidaysApi } from './api'
import { DeleteHolidayModal } from './DeleteHolidayModal'
import { HolidayModal } from './HolidayModal'
import type { Holiday } from './types'
import { UsualHolidaysModal } from './UsualHolidaysModal'
import { FilterBar, SelectFilter, TextFilter } from '@/shared/components/FilterBar'
import { FirstLoad } from '@/shared/components/FirstLoad'
import { Presence } from '@/shared/components/Presence'
import { TableShapes } from '@/shared/components/Shapes'
import { SortableHeader } from '@/shared/components/SortableHeader'
import { SortSelect } from '@/shared/components/SortSelect'
import { formatDate, formatWeekday, todayInManila } from '@/shared/lib/format'
import { matches } from '@/shared/lib/matches'
import { notify } from '@/shared/lib/notify'
import { sortRows, type Sort, type SortColumn } from '@/shared/lib/sorting'

type SortKey = 'date' | 'day' | 'name'

const columns: SortColumn<SortKey>[] = [
  { key: 'date', label: 'Date' },
  { key: 'day', label: 'Day' },
  { key: 'name', label: 'Name' },
]
const sortValues: Record<SortKey, (holiday: Holiday) => string | number> = {
  date: (holiday) => Date.parse(holiday.date),
  day: (holiday) => (new Date(`${holiday.date}T00:00:00Z`).getUTCDay() + 6) % 7, // Monday first
  name: (holiday) => holiday.name,
}

type Dialog = { kind: 'edit'; holiday: Holiday | null } | { kind: 'delete'; holiday: Holiday } | { kind: 'usual' }

export function HolidaysPage() {
  const queryClient = useQueryClient()
  const thisYear = Number(todayInManila().slice(0, 4))
  const [year, setYear] = useState(thisYear)
  const [name, setName] = useState('')
  const [sort, setSort] = useState<Sort<SortKey>>({ by: 'date', dir: 'asc' })
  const [dialog, setDialog] = useState<Dialog | null>(null)
  const opener = useRef<HTMLElement | null>(null)

  const holidays = useQuery({ queryKey: [...HOLIDAYS_KEY, year], queryFn: () => holidaysApi.holidays(year), placeholderData: keepPreviousData })
  const all = holidays.data ?? []
  const shown = sortRows(all, sort, sortValues).filter((holiday) => matches(holiday.name, name))

  function finished(message: string) {
    setDialog(null)
    notify.success(message)
    void queryClient.invalidateQueries({ queryKey: HOLIDAYS_KEY })
    void queryClient.invalidateQueries({ queryKey: ['calendar'] })
  }

  const open = (next: Dialog) => (event: { currentTarget: HTMLElement }) => {
    opener.current = event.currentTarget
    setDialog(next)
  }

  return (
    <div className="stack">
      <div className="row row--between">
        <h1>Holidays</h1>
        <div className="row">
          <button type="button" className="btn" onClick={open({ kind: 'usual' })}>
            Add usual holidays
          </button>
          <button type="button" className="btn btn-primary" onClick={open({ kind: 'edit', holiday: null })}>
            Add holiday
          </button>
        </div>
      </div>

      <FilterBar label="Filter holidays">
        <SelectFilter
          id="holidays-year"
          label="Year"
          value={String(year)}
          onChange={(value) => setYear(Number(value))}
          options={[-1, 0, 1, 2, 3].map((offset) => ({ value: String(thisYear + offset), label: String(thisYear + offset) }))}
        />
        <TextFilter id="holidays-name" label="Name" value={name} onChange={setName} />
        <SortSelect id="holidays-sort" columns={columns} sort={sort} onSort={setSort} phoneOnly />
      </FilterBar>

      <FirstLoad pending={holidays.isPending} label="Loading holidays…" shapes={<TableShapes columns={columns} rows={8} actions={2} />}>
        {holidays.isError && (
          <div role="alert" className="alert alert--error">
            Could not load holidays. Please try again.
          </div>
        )}
        {holidays.data && !holidays.isPlaceholderData && shown.length === 0 && (
          <p>{all.length === 0 ? `No holidays in ${year} yet. Start with "Add usual holidays".` : 'No holidays match.'}</p>
        )}
        {shown.length > 0 && (
          <table className="data-table" aria-label={`Holidays in ${year}`}>
            <thead>
              <tr>
                {columns.map((column) => (
                  <SortableHeader key={column.key} column={column} sort={sort} onSort={setSort} />
                ))}
                <th scope="col" className="data-col--actions">
                  <span className="sr-only">Actions</span>
                </th>
              </tr>
            </thead>
            <tbody>
              {shown.map((holiday) => (
                <tr key={holiday.id}>
                  <th scope="row" data-label="Date">
                    {formatDate(holiday.date)}
                  </th>
                  <td data-label="Day">{formatWeekday(holiday.date)}</td>
                  <td data-label="Name">{holiday.name}</td>
                  <td className="data-cell--actions">
                    <span className="row row--nowrap">
                      <button type="button" className="btn" aria-label={`Edit ${holiday.name}`} onClick={open({ kind: 'edit', holiday })}>
                        Edit
                      </button>
                      <button type="button" className="btn" aria-label={`Delete ${holiday.name}`} onClick={open({ kind: 'delete', holiday })}>
                        Delete
                      </button>
                    </span>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </FirstLoad>

      <Presence>
        {dialog?.kind === 'edit' && (
          <HolidayModal
            holiday={dialog.holiday}
            year={year}
            returnFocusTo={opener}
            onClose={() => setDialog(null)}
            onSaved={() => finished(dialog.holiday ? 'Holiday saved.' : 'Holiday added.')}
          />
        )}
      </Presence>
      <Presence>
        {dialog?.kind === 'delete' && (
          <DeleteHolidayModal holiday={dialog.holiday} returnFocusTo={opener} onClose={() => setDialog(null)} onDeleted={() => finished('Holiday deleted.')} />
        )}
      </Presence>
      <Presence>
        {dialog?.kind === 'usual' && (
          <UsualHolidaysModal
            year={year}
            returnFocusTo={opener}
            onClose={() => setDialog(null)}
            onAdded={(count) => finished(`Added ${count} ${count === 1 ? 'holiday' : 'holidays'}.`)}
          />
        )}
      </Presence>
    </div>
  )
}
