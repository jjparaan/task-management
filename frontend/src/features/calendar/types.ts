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
}

export interface CalendarMember {
  userId: string
  name: string
  /** An active member of the team; the others are here because they have a day in this month. */
  canAssign: boolean
  days: number
  specialDays: number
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
}

export interface DaysOffInput {
  userId: string
  from: string
  to: string
  confirm: boolean
}

/** `StartOver` is shown as "Redo auto-assigned days". */
export type AutoAssignMode = 'FillEmpty' | 'StartOver'

export interface AutoAssignOptions {
  month: string
  includeWeekends: boolean
  includeHolidays: boolean
  mode: AutoAssignMode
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
