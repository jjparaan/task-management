/** Days are yyyy-MM-dd and months yyyy-MM, all in Philippine time. */
export type AssignmentSource = 'Manual' | 'Auto'

export interface CalendarTeam {
  id: string
  name: string
  canManage: boolean
  /** The caller is in it or leads it. */
  isMine: boolean
}

export interface CalendarPerson {
  userId: string
  name: string
  source: AssignmentSource
}

export interface CalendarDay {
  date: string
  isWeekend: boolean
  holiday: string | null
  people: CalendarPerson[]
  /** User ids; null for someone who may only view. */
  daysOff: string[] | null
  /** Those of `daysOff` whose leave was unexpected; null in the same case. */
  onLeave: string[] | null
}

export interface CalendarMember {
  userId: string
  name: string
  /** An active member of the team; the others are here because they have a day in this month. */
  canAssign: boolean
  days: number
  specialDays: number
}

/** A name that was moved to another day by hand, or traded places with someone, and why. */
export interface MoveNote {
  id: string
  userId: string
  name: string
  from: string
  to: string
  swapWith: string | null
  swapName: string | null
  reason: string | null
  by: string
  at: string
}

export interface Calendar {
  teamId: string
  teamName: string
  month: string
  today: string
  /** The last day anyone can be assigned. */
  lastDay: string
  canManage: boolean
  membersPerDay: number
  days: CalendarDay[]
  members: CalendarMember[]
  /** Oldest first; null for someone who may only view. */
  notes: MoveNote[] | null
}

export interface DaysOffInput {
  userId: string
  from: string
  to: string
  confirm: boolean
}

/** A day someone on leave was assigned, and who is free to take it over, fewest days first. */
export interface LeaveDay {
  date: string
  free: { userId: string; name: string; days: number }[]
  suggestedUserId: string | null
}

export interface UnexpectedLeaveInput {
  userId: string
  from: string
  to: string
  /** One for each day that was shown; null leaves the place empty. */
  covers: { date: string; userId: string | null }[]
}

/** `StartOver` is shown as "Redo auto-assigned days". */
export type AutoAssignMode = 'FillEmpty' | 'StartOver'

export interface AutoAssignOptions {
  month: string
  includeWeekends: boolean
  includeHolidays: boolean
  mode: AutoAssignMode
}

/** A day changed by hand: who it should have, and who it had on screen before that. */
export interface DayPeople {
  date: string
  userIds: string[]
  expectedUserIds: string[]
}

/** What is stored about one move. */
export interface MoveNoteInput {
  userId: string
  from: string
  to: string
  swapWith: string | null
  reason: string | null
}

export interface PlannedPerson {
  date: string
  userId: string
  name: string
}

/** A plan worked out by the server; nothing is stored until it is saved with its fingerprint. */
export interface Plan {
  fingerprint: string
  added: PlannedPerson[]
  removed: PlannedPerson[]
  shortDays: { date: string; assigned: number; needed: number }[]
  totals: { userId: string; name: string; daysBefore: number; days: number; specialDays: number }[]
}
