/** One notification is one team's empty month (yyyy-MM). */
export interface NotificationKey {
  teamId: string
  month: string
}

export interface NotificationItem extends NotificationKey {
  teamName: string
  read: boolean
}

/** At most 50 items, unread first; both counts cover every notification, so the badge is always the true unread total. */
export interface Notifications {
  items: NotificationItem[]
  unreadCount: number
  totalCount: number
}
