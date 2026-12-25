import { describe, expect, it } from 'vitest'
import { nextSort, sortParams, sortRows } from './sorting'

const rows = [
  { id: 1, name: 'beta', size: 10 },
  { id: 2, name: 'Alpha', size: null },
  { id: 3, name: 'item 10', size: 2 },
  { id: 4, name: 'item 9', size: 10 },
]
const values = { name: (r: (typeof rows)[0]) => r.name, size: (r: (typeof rows)[0]) => r.size, place: (_: unknown, i: number) => i }
const ids = (by: 'name' | 'size' | 'place', dir: 'asc' | 'desc') => sortRows(rows, { by, dir }, values).map((r) => r.id)

describe('sortRows', () => {
  it('ignores case, reads numbers in text, and leaves the source alone', () => {
    expect(ids('name', 'asc')).toEqual([2, 1, 4, 3])
    expect(ids('name', 'desc')).toEqual([3, 4, 1, 2])
    expect(rows.map((r) => r.id)).toEqual([1, 2, 3, 4])
  })

  it('puts blanks last and keeps equal rows in order, both ways', () => {
    expect(ids('size', 'asc')).toEqual([3, 1, 4, 2])
    expect(ids('size', 'desc')).toEqual([1, 4, 3, 2])
  })

  it('can follow the given order, and does without a sort', () => {
    expect(ids('place', 'desc')).toEqual([4, 3, 2, 1])
    expect(sortRows(rows, null, values)).toEqual(rows)
  })
})

describe('nextSort and sortParams', () => {
  it('sorts a new column ascending and reverses the current one', () => {
    expect(nextSort(null, 'a')).toEqual({ by: 'a', dir: 'asc' })
    expect(nextSort({ by: 'a', dir: 'asc' }, 'a')).toEqual({ by: 'a', dir: 'desc' })
    expect(nextSort({ by: 'a', dir: 'desc' }, 'a')).toEqual({ by: 'a', dir: 'asc' })
    expect(nextSort({ by: 'a', dir: 'asc' }, 'b')).toEqual({ by: 'b', dir: 'asc' })
  })

  it('sends nothing for the initial order', () => {
    expect(sortParams({ by: 'at', dir: 'desc' }, { by: 'at', dir: 'desc' })).toEqual({})
    expect(sortParams({ by: 'at', dir: 'asc' }, { by: 'at', dir: 'desc' })).toEqual({ sort: 'at', dir: 'asc' })
  })
})
