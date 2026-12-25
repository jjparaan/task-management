import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { adminAuditApi } from './api'
import { AuditEntryRow } from './AuditEntryRow'
import { AuditFilters, type AuditFilterValues } from './AuditFilters'
import { AuditShapes } from './AuditShapes'
import { FirstLoad } from '@/shared/components/FirstLoad'
import { Pagination } from '@/shared/components/Pagination'
import { SortableHeader } from '@/shared/components/SortableHeader'
import { SortSelect } from '@/shared/components/SortSelect'
import { sortParams, type Sort, type SortColumn } from '@/shared/lib/sorting'
import { useDebouncedSearch } from '@/shared/lib/useDebouncedSearch'

/** The keys are the names the API sorts by. */
type SortKey = 'at' | 'area' | 'details' | 'by'

const columns: SortColumn<SortKey>[] = [
  { key: 'at', label: 'Audited On' },
  { key: 'area', label: 'Area' },
  { key: 'details', label: 'Details' },
  { key: 'by', label: 'By' },
]
const newestFirst: Sort<SortKey> = { by: 'at', dir: 'desc' }

/** The Audit log: a read-only, filterable, paged list of who did what and when, newest first unless a column is chosen. */
export function AuditLogPage() {
  const [filters, setFilters] = useState<AuditFilterValues>({ from: '', to: '', role: '', actorId: '', area: '' })
  const [page, setPage] = useState(1)
  const { input: searchInput, setInput: setSearchInput, term: search } = useDebouncedSearch(() => setPage(1))

  const [sort, setSort] = useState(newestFirst)
  const changeSort = (next: Sort<SortKey>) => {
    setSort(next)
    setPage(1)
  }

  const options = useQuery({ queryKey: ['admin', 'audit', 'filters'], queryFn: adminAuditApi.filters })

  const params = {
    from: filters.from || undefined,
    to: filters.to || undefined,
    role: filters.role || undefined,
    actorId: filters.actorId || undefined,
    area: filters.area || undefined,
    search: search || undefined,
    page,
    ...sortParams(sort, newestFirst),
  }
  const list = useQuery({
    queryKey: ['admin', 'audit', 'list', params],
    queryFn: () => adminAuditApi.list(params),
    placeholderData: keepPreviousData,
  })
  const data = list.data

  return (
    <div className="stack">
      <h1>Audit log</h1>

      <AuditFilters
        values={filters}
        search={searchInput}
        options={options.data}
        onChange={(patch) => {
          setFilters((previous) => ({ ...previous, ...patch }))
          setPage(1)
        }}
        onSearch={setSearchInput}
      >
        <SortSelect id="audit-sort" columns={columns} sort={sort} onSort={changeSort} phoneOnly />
      </AuditFilters>

      <FirstLoad pending={list.isPending} label="Loading the audit log…" shapes={<AuditShapes />}>
        {list.isError && (
          <div role="alert" className="alert alert--error">
            Could not load the audit log. Please try again.
          </div>
        )}
        {data && data.items.length === 0 && <p>No entries match.</p>}
        {data && data.items.length > 0 && (
          <>
            <table className="audit-grid" role="table" aria-label="Audit entries">
              <thead role="rowgroup">
                <tr role="row">
                  {columns.map((column) => (
                    <SortableHeader key={column.key} column={column} sort={sort} onSort={changeSort} />
                  ))}
                  <th role="columnheader" scope="col"><span className="sr-only">Show details</span></th>
                </tr>
              </thead>
              {data.items.map((entry) => (
                <AuditEntryRow key={entry.id} entry={entry} />
              ))}
            </table>
            <Pagination page={page} pageSize={data.pageSize} total={data.total} onChange={setPage} />
          </>
        )}
      </FirstLoad>

    </div>
  )
}
