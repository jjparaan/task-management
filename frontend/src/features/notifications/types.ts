/** One notification is one team's empty month (yyyy-MM). */
export interface NotificationKey {
  teamId: string
  month: string
}

export interface NotificationItem extends NotificationKey {
  teamName: string
  read: boolean
}

/** One date of a reminder from My Calendar that is due. */
export interface ReminderKey {
  entryId: string
  /** yyyy-MM-dd. */
  date: string
}

export interface ReminderItem extends ReminderKey {
  title: string
  /** HH:mm, or null. */
  time: string | null
  read: boolean
}

/** At most 50 of each kind, unread first; both counts cover every one, so the badge is always the true unread total. */
export interface Notifications {
  items: NotificationItem[]
  reminders: ReminderItem[]
  unreadCount: number
  totalCount: number
}
