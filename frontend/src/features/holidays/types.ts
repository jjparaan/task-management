export interface Holiday {
  id: string
  /** yyyy-MM-dd */
  date: string
  name: string
}

export interface HolidayInput {
  date: string
  name: string
}

export interface UsualHoliday extends HolidayInput {
  /** The date already has a holiday. */
  alreadyListed: boolean
}
