export type EntryKind = 'Reminder' | 'Note'
export type Repeat = 'None' | 'Daily' | 'Weekly' | 'Monthly' | 'Yearly'

/** What an entry is saved with. What comes after `date` counts for a reminder only. */
export interface MyEntryInput {
  kind: EntryKind
  title: string
  details: string | null
  /** yyyy-MM-dd; the first one when it repeats. */
  date: string
  /** HH:mm. */
  time: string | null
  daysBefore: number
  repeat: Repeat
  /** The last day a repeat may fall on; null when it has no end. */
  until: string | null
}

/** An entry on one of its dates: a repeating one is listed once per date. */
export interface MyEntry extends MyEntryInput {
  id: string
  /** The date it was saved with; `date` differs from it only when it repeats. */
  firstDate: string
}

export interface MyDay {
  date: string
  isWeekend: boolean
  holiday: string | null
  /** The team this person is assigned to that day in the Scheduler. */
  teamName: string | null
  dayOff: boolean
}

export interface MyMonth {
  /** yyyy-MM. */
  month: string
  today: string
  /** What `Remind me` starts with, from System Config. */
  defaultDaysBefore: number
  days: MyDay[]
  entries: MyEntry[]
}
