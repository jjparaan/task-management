import { describe, expect, it } from 'vitest'
import { addMonths, dayRuns, isMonth, monthGrid, monthLabel } from './month'

describe('monthGrid', () => {
  it('starts on Monday and leaves blanks where a week reaches into another month', () => {
    const january = monthGrid('2027-01') // Jan 1, 2027 is a Friday
    expect(january.slice(0, 5)).toEqual([null, null, null, null, '2027-01-01'])
    expect(january).toHaveLength(35)
    expect(january[34]).toBe('2027-01-31')
  })

  it('needs exactly four weeks for a February that starts on a Monday, and six when a month spills over', () => {
    expect(monthGrid('2027-02')).toHaveLength(28)
    expect(monthGrid('2027-02')).not.toContain(null)
    expect(monthGrid('2027-05')).toHaveLength(42) // starts on a Saturday, 31 days
  })

  it('has February 29 in a leap year only', () => {
    expect(monthGrid('2028-02')).toContain('2028-02-29')
    expect(monthGrid('2027-02')).not.toContain('2027-02-29')
  })
})

it('moves between months across a year end', () => {
  expect(addMonths('2026-12', 1)).toBe('2027-01')
  expect(addMonths('2027-01', -1)).toBe('2026-12')
  expect(monthLabel('2027-01')).toBe('January 2027')
})

it('accepts only a real month from the address', () => {
  expect(isMonth('2027-01')).toBe(true)
  for (const text of ['2027-13', '2027-00', '2027-1', '1999-01', 'abc', '', null]) expect(isMonth(text)).toBe(false)
})

it('joins days that follow each other, also across a month end', () => {
  expect(dayRuns(['2027-01-04', '2027-01-05', '2027-01-09', '2027-01-31', '2027-02-01'])).toEqual([
    { from: '2027-01-04', to: '2027-01-05' },
    { from: '2027-01-09', to: '2027-01-09' },
    { from: '2027-01-31', to: '2027-02-01' },
  ])
  expect(dayRuns([])).toEqual([])
})
