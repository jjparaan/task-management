import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useState } from 'react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { SortableHeader } from './SortableHeader'
import { SortSelect } from './SortSelect'
import type { Sort } from '@/shared/lib/sorting'
import { stubPhone } from '@/shared/test/screenWidth'

type Key = 'name' | 'total'
const columns: { key: Key; label: string }[] = [
  { key: 'name', label: 'Name' },
  { key: 'total', label: 'Total' },
]

function Demo({ initial = { by: 'name', dir: 'asc' }, phoneOnly }: { initial?: Sort<Key> | null; phoneOnly?: boolean }) {
  const [sort, setSort] = useState<Sort<Key> | null>(initial)
  return (
    <>
      <SortSelect id="demo-sort" columns={columns} sort={sort} onSort={setSort} phoneOnly={phoneOnly} />
      <table>
        <thead>
          <tr>
            {columns.map((column) => (
              <SortableHeader key={column.key} column={column} sort={sort} onSort={setSort} />
            ))}
          </tr>
        </thead>
      </table>
    </>
  )
}

const header = (name: string) => screen.getByRole('columnheader', { name })

describe('SortableHeader', () => {
  afterEach(() => vi.unstubAllGlobals())

  it('marks the sorted column, and a click or a key sorts and reverses', async () => {
    const user = userEvent.setup()
    render(<Demo />)
    expect(header('Name')).toHaveAttribute('aria-sort', 'ascending')
    expect(header('Total')).not.toHaveAttribute('aria-sort')

    await user.click(within(header('Total')).getByRole('button', { name: 'Total' }))
    expect(header('Total')).toHaveAttribute('aria-sort', 'ascending')
    expect(header('Name')).not.toHaveAttribute('aria-sort')

    await user.keyboard('{Enter}')
    expect(header('Total')).toHaveAttribute('aria-sort', 'descending')
  })

  it('has no button on a phone, where the header row is hidden and the select takes over', async () => {
    const user = userEvent.setup()
    stubPhone()
    render(<Demo phoneOnly />)
    expect(header('Name')).toHaveTextContent('Name')
    expect(screen.queryByRole('button')).not.toBeInTheDocument()

    await user.selectOptions(screen.getByLabelText('Sort by'), 'Total, descending')
    expect(header('Total')).toHaveAttribute('aria-sort', 'descending')
  })
})

describe('SortSelect', () => {
  it('offers each column both ways and shows the current order', () => {
    render(<Demo />)
    const select = screen.getByLabelText('Sort by')
    expect(within(select).getAllByRole('option').map((o) => o.textContent)).toEqual([
      'Name, ascending', 'Name, descending', 'Total, ascending', 'Total, descending',
    ])
    expect(select).toHaveDisplayValue('Name, ascending')
  })

  it('is left out on a wide screen when it is for phones only', () => {
    render(<Demo phoneOnly />)
    expect(screen.queryByLabelText('Sort by')).not.toBeInTheDocument()
  })

  it('says so while no column is sorted', () => {
    render(<Demo initial={null} />)
    expect(screen.getByLabelText('Sort by')).toHaveDisplayValue('Choose a column')
  })
})
