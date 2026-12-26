import type { Calendar, CalendarDay, DayPeople, MoveNoteInput, Plan, PlannedPerson } from './types'
import { formatDateOnly } from '@/shared/lib/format'

/** A name picked up from one day. */
export interface Picked {
  userId: string
  from: string
}

/** A name dropped on another day, or on someone there to trade places with. */
export interface Move extends Picked {
  to: string
  swapWith?: string
  /** Why, if the person said so. */
  reason?: string
}

/** A move as it reads afterwards: a name dragged on from where it was just dropped is still one move. */
export interface MoveLine extends Move {
  /** Which of the moves holds its reason. */
  index: number
  name: string
  swapName?: string
}

/** Who is on each day (by date), as user ids. */
type Board = Map<string, string[]>

/** A plan as it looks after moves by hand, and what those moves did. */
export interface Draft {
  plan: Plan
  /** Days auto-assign could not fill, apart from those the moves made worse. */
  unfilled: Plan['shortDays']
  /** The days that were changed by hand, for saving. */
  days: DayPeople[]
  /** The same changes move by move, for the reasons. */
  lines: MoveLine[]
  /** How many names were moved. */
  moved: number
  /** What the moves made worse, in words. */
  warnings: string[]
}

const isSpecial = (day: CalendarDay) => day.isWeekend || day.holiday !== null

function boardOf(calendar: Calendar, plan: Plan | null): Board {
  const removed = new Set(plan?.removed.map((p) => `${p.date} ${p.userId}`))
  const board: Board = new Map(calendar.days.map((day) => [day.date, day.people.map((p) => p.userId).filter((id) => !removed.has(`${day.date} ${id}`))]))
  for (const { date, userId } of plan?.added ?? []) board.get(date)?.push(userId)
  return board
}

/** Whether a name can be picked up: someone still in the team, on today or a later day. */
export const canPick = (calendar: Calendar, { userId, from }: Picked): boolean =>
  calendar.canManage && from >= calendar.today && calendar.members.some((m) => m.userId === userId && m.canAssign)

/** Why a move cannot be made, in a few words; null when it can. */
function refusal(calendar: Calendar, board: Board, { userId, from, to, swapWith }: Move): string | null {
  const cannotJoin = (id: string, date: string): string | null => {
    const day = calendar.days.find((d) => d.date === date)
    if (!day) return 'Not in this month'
    if (date < calendar.today) return 'Day has passed'
    if (date > calendar.lastDay) return 'Too far ahead'
    if (day.daysOff?.includes(id)) return 'Day off'
    if (board.get(date)?.includes(id)) return 'Already on'
    return null
  }
  const problem = cannotJoin(userId, to)
  if (problem || !swapWith) return problem
  const name = calendar.members.find((m) => m.userId === swapWith)?.name ?? 'They'
  if (!canPick(calendar, { userId: swapWith, from: to })) return `${name} cannot be moved`
  const other = cannotJoin(swapWith, from)
  return other && `${name}, ${formatDateOnly(from)}: ${other.toLowerCase()}`
}

function apply(board: Board, { userId, from, to, swapWith }: Move) {
  const replace = (date: string, out: string | undefined, into: string | undefined) =>
    board.set(date, [...board.get(date)!.filter((id) => id !== out), ...(into ? [into] : [])])
  replace(from, userId, swapWith)
  replace(to, swapWith, userId)
}

/** The days after these moves. One that no longer fits, because the calendar changed under it, is left out. */
function replay(calendar: Calendar, base: Board, moves: Move[]) {
  const board: Board = new Map(base)
  const lines: Omit<MoveLine, 'name'>[] = []
  moves.forEach((move, index) => {
    if (!board.get(move.from)?.includes(move.userId) || refusal(calendar, board, move)) return
    apply(board, move)
    addLine(lines, move, index)
  })
  return { board, lines }
}

/** Adds a move to the list, joined to the one it carries on from. One that is taken back leaves nothing. */
function addLine(lines: Omit<MoveLine, 'name'>[], move: Move, index: number) {
  const lastWith = (userId: string, date: string) =>
    lines.reduce((found, l, i) => ((l.userId === userId || l.swapWith === userId) && (l.from === date || l.to === date) ? i : found), -1)
  const at = lastWith(move.userId, move.from)
  const last = lines[at]
  if (last && !move.swapWith && !last.swapWith && last.to === move.from) {
    if (last.from === move.to) lines.splice(at, 1)
    else lines[at] = { ...last, to: move.to }
  } else if (last?.swapWith && move.swapWith && at === lastWith(move.swapWith, move.to) && [last.from, last.to].includes(move.to)) lines.splice(at, 1)
  else lines.push({ ...move, index })
}

/** What is stored about these moves. */
export const notesOf = (lines: MoveLine[]): MoveNoteInput[] =>
  lines.map(({ userId, from, to, swapWith, reason }) => ({ userId, from, to, swapWith: swapWith ?? null, reason: reason?.trim() || null }))

/** For a name that is held: why it cannot be dropped on a day, or on someone there. Null when it can. */
export function dropCheck(calendar: Calendar, plan: Plan | null, moves: Move[], held: Picked): (to: string, swapWith?: string) => string | null {
  const { board } = replay(calendar, boardOf(calendar, plan), moves)
  return (to, swapWith) => refusal(calendar, board, { ...held, to, swapWith })
}

/** Works out what the calendar looks like with these moves made on top of the plan (if any). */
export function draftOf(calendar: Calendar, auto: Plan | null, moves: Move[]): Draft {
  const base = boardOf(calendar, auto)
  const { board, lines } = replay(calendar, base, moves)
  const names = new Map([...calendar.members, ...calendar.days.flatMap((d) => d.people)].map((p) => [p.userId, p.name]))
  const nameOf = (userId: string) => names.get(userId) ?? 'Someone'
  const person = (date: string, userId: string): PlannedPerson => ({ date, userId, name: nameOf(userId) })
  const without = (ids: string[], others: string[]) => ids.filter((id) => !others.includes(id))

  const added: PlannedPerson[] = []
  const removed: PlannedPerson[] = []
  const days: DayPeople[] = []
  const badDays: string[] = []
  const shortDays: Plan['shortDays'] = []
  const unfilled: Plan['shortDays'] = []
  const needed = calendar.membersPerDay
  let count = 0
  for (const day of calendar.days) {
    const saved = day.people.map((p) => p.userId)
    const [before, after] = [base.get(day.date)!, board.get(day.date)!]
    added.push(...without(after, saved).map((id) => person(day.date, id)))
    removed.push(...without(saved, after).map((id) => person(day.date, id)))

    const joined = without(after, before)
    if (joined.length > 0 || without(before, after).length > 0) {
      count += joined.length
      days.push({ date: day.date, userIds: after, expectedUserIds: before })
    }
    const planned = auto?.shortDays.find((d) => d.date === day.date)
    // A weekend or holiday that nobody is on is not short, unless it was meant to be filled.
    const short = after.length < needed && (after.length > 0 || !isSpecial(day) || planned !== undefined || before.length >= needed)
    if (after.length > needed && after.length > before.length) badDays.push(`${formatDateOnly(day.date)} has more than needed: ${after.length} of ${needed}.`)
    else if (short && after.length < before.length) {
      badDays.push(`${formatDateOnly(day.date)} is short: ${after.length} of ${needed}.`)
      shortDays.push({ date: day.date, assigned: after.length, needed })
    } else if (short && planned) unfilled.push(after.length === before.length ? planned : { date: day.date, assigned: after.length, needed })
  }

  const specialDates = new Set(calendar.days.filter(isSpecial).map((d) => d.date))
  const of = (list: PlannedPerson[], id: string, special = false) => list.filter((p) => p.userId === id && (!special || specialDates.has(p.date))).length
  const members = calendar.members.map((m) => ({
    ...m,
    daysNow: m.days + of(added, m.userId) - of(removed, m.userId),
    specialNow: m.specialDays + of(added, m.userId, true) - of(removed, m.userId, true),
  }))
  return {
    plan: {
      fingerprint: auto?.fingerprint ?? '',
      added,
      removed,
      shortDays: [...shortDays, ...unfilled],
      totals: members.map((m) => ({ userId: m.userId, name: m.name, daysBefore: m.days, days: m.daysNow, specialDays: m.specialNow })),
    },
    unfilled,
    days,
    lines: lines.map((line) => ({ ...line, name: nameOf(line.userId), swapName: line.swapWith && nameOf(line.swapWith) })),
    moved: count,
    warnings: [...unevenSpecial(calendar, base, board, specialDates), ...badDays],
  }
}

/** Auto-assign keeps weekends and holidays within one day of each other. Says so when the moves have widened a larger gap. */
function unevenSpecial(calendar: Calendar, base: Board, board: Board, specialDates: Set<string>): string[] {
  const spread = (on: Board) => {
    const counts = calendar.members
      .filter((m) => m.canAssign)
      .map((m) => ({ name: m.name, days: [...specialDates].filter((date) => on.get(date)!.includes(m.userId)).length }))
      .sort((a, b) => b.days - a.days)
    return { most: counts[0], fewest: counts[counts.length - 1], gap: counts.length > 0 ? counts[0].days - counts[counts.length - 1].days : 0 }
  }
  const now = spread(board)
  if (now.gap <= 1 || now.gap <= spread(base).gap) return []
  return [`Weekends and holidays are no longer even: ${now.most.name} has ${now.most.days}, ${now.fewest.name} has ${now.fewest.days}.`]
}
