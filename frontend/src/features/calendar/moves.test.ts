import { describe, expect, it } from 'vitest'
import { canPick, draftOf, dropCheck, notesOf } from './moves'
import type { Move } from './moves'
import { calendar, plan } from '@/shared/test/calendar'

const d = (day: number) => `2027-01-${String(day).padStart(2, '0')}`
const move = (userId: string, from: number, to: number, swapWith?: string): Move => ({ userId, from: d(from), to: d(to), swapWith })
/** Two each on two weekend days, so that weekends start level: Ana and Ben on Saturday the 16th, Cara and Ana's ordinary days as they were. */
const withWeekend = () => {
  const month = calendar()
  const on = (date: string, ids: string[]) => {
    const day = month.days.find((x) => x.date === date)!
    day.people = ids.map((userId) => ({ userId, name: month.members.find((m) => m.userId === userId)!.name, source: 'Auto' }))
  }
  on(d(16), ['u1', 'u2'])
  on(d(17), ['u3'])
  for (const member of month.members) member.specialDays = 1
  return month
}

describe('moving names', () => {
  it('moves one person: the day they left is short, the day they joined is not', () => {
    const draft = draftOf(calendar(), null, [move('u1', 12, 13)])

    expect(draft.moved).toBe(1)
    expect(draft.plan.added).toEqual([{ date: d(13), userId: 'u1', name: 'Ana Cruz' }])
    expect(draft.plan.removed).toEqual([{ date: d(12), userId: 'u1', name: 'Ana Cruz' }])
    expect(draft.days).toEqual([
      { date: d(12), userIds: ['u2'], expectedUserIds: ['u1', 'u2'] },
      { date: d(13), userIds: ['u3', 'u1'], expectedUserIds: ['u3'] },
    ])
    expect(draft.warnings).toEqual(['Tue, Jan 12 is short: 1 of 2.'])
    expect(draft.plan.totals.map((t) => t.days)).toEqual([3, 2, 2])
  })

  it('swaps two people without a warning when both days keep their number and weekends stay even', () => {
    const draft = draftOf(calendar(), null, [move('u1', 12, 13, 'u3')])

    expect(draft.moved).toBe(2)
    expect(draft.days.map((day) => day.userIds)).toEqual([['u2', 'u3'], ['u1']])
    expect(draft.warnings).toEqual([])
  })

  it('warns about a day with too many people', () => {
    expect(draftOf(calendar(), null, [move('u3', 13, 12)]).warnings).toEqual(['Tue, Jan 12 has more than needed: 3 of 2.', 'Wed, Jan 13 is short: 0 of 2.'])
  })

  it('warns when weekends and holidays stop being even, and not while they are', () => {
    expect(draftOf(withWeekend(), null, [move('u1', 16, 17, 'u3')]).warnings).toEqual([])
    // Ana takes Cara's Sunday for a weekday: two against none.
    expect(draftOf(withWeekend(), null, [move('u1', 12, 17, 'u3')]).warnings).toEqual(['Weekends and holidays are no longer even: Ana Cruz has 2, Cara Lim has 0.'])
  })

  it('leaves nothing over when a name goes back where it was', () => {
    const draft = draftOf(calendar(), null, [move('u1', 12, 13), move('u1', 13, 12)])
    expect([draft.moved, draft.days, draft.plan.added, draft.plan.removed, draft.warnings]).toEqual([0, [], [], [], []])
  })

  it('lists what happened move by move, joining a name that was dragged on, with its reason', () => {
    const lines = (...moves: Move[]) => draftOf(calendar(), null, moves).lines
    const why = { ...move('u1', 12, 13), reason: ' Training ' }

    // Ana goes on from the 13th to the 18th while Cara moves in between: still one move for Ana.
    expect(notesOf(lines(why, move('u3', 13, 19), move('u1', 13, 18)))).toEqual([
      { userId: 'u1', from: d(12), to: d(18), swapWith: null, reason: 'Training' },
      { userId: 'u3', from: d(13), to: d(19), swapWith: null, reason: null },
    ])
    expect(lines(why, move('u1', 13, 12))).toEqual([])
    // Another day of the same person is another move.
    expect(lines(move('u1', 12, 13), move('u1', 14, 18))).toHaveLength(2)
  })

  it('lists a swap once, and a swap that is taken back not at all', () => {
    const swap = move('u1', 12, 13, 'u3')
    expect(draftOf(calendar(), null, [swap]).lines).toEqual([{ ...swap, index: 0, name: 'Ana Cruz', swapName: 'Cara Lim' }])
    expect(draftOf(calendar(), null, [swap, move('u1', 13, 12, 'u3')]).lines).toEqual([])
    expect(draftOf(calendar(), null, [swap, move('u3', 12, 13, 'u1')]).lines).toEqual([])
    // Ana moves on after the swap: both are true, so both are kept.
    expect(draftOf(calendar(), null, [swap, move('u1', 13, 18)]).lines).toHaveLength(2)
  })

  it('works on top of a plan, and counts from what the plan shows', () => {
    // The plan puts Ana on the 13th and takes Ben off the 12th.
    const draft = draftOf(calendar(), plan(), [move('u1', 13, 18)])

    expect(draft.moved).toBe(1)
    expect(draft.plan.added).toEqual([{ date: d(18), userId: 'u1', name: 'Ana Cruz' }])
    expect(draft.days[0]).toEqual({ date: d(13), userIds: ['u3'], expectedUserIds: ['u3', 'u1'] })
    expect(draft.warnings).toEqual(['Wed, Jan 13 is short: 1 of 2.'])
    expect(draft.unfilled).toEqual([{ date: d(15), assigned: 1, needed: 2 }])
    expect(draft.plan.fingerprint).toBe('fp-1')
  })

  it('says why a name cannot be dropped somewhere', () => {
    const month = calendar()
    const ben = dropCheck(month, null, [], { userId: 'u2', from: d(12) })
    expect(ben(d(13))).toBeNull()
    expect(ben(d(13), 'u3')).toBeNull()
    expect(ben(d(14))).toBe('Already on')
    expect(ben(d(15))).toBe('Day off')
    expect(ben(d(5))).toBe('Day has passed')
    // Trading needs both to fit: Ben is off on the 15th.
    const cara = dropCheck(month, null, [move('u3', 13, 15)], { userId: 'u3', from: d(15) })
    expect(cara(d(12), 'u2')).toBe('Ben Diaz, Fri, Jan 15: day off')
    expect(cara(d(12))).toBeNull()
  })

  it('lets only names on today and later days be picked up, by someone who manages', () => {
    expect(canPick(calendar(), { userId: 'u1', from: d(12) })).toBe(true)
    expect(canPick(calendar(), { userId: 'u1', from: d(5) })).toBe(false)
    expect(canPick(calendar({ canManage: false }), { userId: 'u1', from: d(12) })).toBe(false)
    expect(canPick(calendar(), { userId: 'gone', from: d(12) })).toBe(false)
  })
})
