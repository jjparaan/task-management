import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useRef, useState } from 'react'
import type { ReactNode } from 'react'
import { Link } from 'react-router-dom'
import { notificationsApi } from './api'
import type { NotificationKey, Notifications, ReminderItem, ReminderKey } from './types'
import { Presence, useClosing } from '@/shared/components/Presence'
import { formatDateOnly, formatMonth, formatTime, todayInManila } from '@/shared/lib/format'

const PANEL_ID = 'notifications-panel'
/** Under 'calendar', so whatever refreshes a calendar (a saved day, a reminder, a team, a setting) refreshes the bell too. */
const NOTIFICATIONS_KEY = ['calendar', 'notifications']

const BellIcon = () => (
  <svg viewBox="0 0 24 24" width="20" height="20" aria-hidden="true" focusable="false">
    <path d="M6 9a6 6 0 0 1 12 0c0 5 2 6 2 6H4s2-1 2-6M10 19a2 2 0 0 0 4 0" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" fill="none" />
  </svg>
)

const EyeOffIcon = () => (
  <svg viewBox="0 0 24 24" width="32" height="32" aria-hidden="true" focusable="false">
    <path
      d="M17.94 17.94A10.07 10.07 0 0 1 12 20c-7 0-11-8-11-8a18.45 18.45 0 0 1 5.06-5.94M9.9 4.24A9.12 9.12 0 0 1 12 4c7 0 11 8 11 8a18.5 18.5 0 0 1-2.16 3.19m-6.72-1.07a3 3 0 1 1-4.24-4.24M1 1l22 22"
      stroke="currentColor"
      strokeWidth="2"
      strokeLinecap="round"
      strokeLinejoin="round"
      fill="none"
    />
  </svg>
)

/** The rows as the server will answer once these are read, so the row and the badge change before it does. */
const withRead = <T extends { read: boolean }>(rows: T[], isRead: (row: T) => boolean): T[] => rows.map((row) => (!row.read && isRead(row) ? { ...row, read: true } : row))
const oneLess = (data: Notifications) => Math.max(0, data.unreadCount - 1)

/** "Send report, tomorrow, 3:00 PM". */
function reminderText({ title, date, time }: ReminderItem): string {
  const days = (Date.parse(date) - Date.parse(todayInManila())) / 86_400_000
  const day = days === 0 ? 'today' : days === 1 ? 'tomorrow' : formatDateOnly(date)
  return [title, day, time && formatTime(time)].filter(Boolean).join(', ')
}

interface Row {
  key: string
  text: string
  to: string
  read: boolean
  markRead: () => void
}

/**
 * The top bar's bell: a person's own reminders that are due and, for those who manage a team, one row per month in which nobody
 * is assigned. Unread ones are shaded and counted on the badge. Choosing a row marks it read and opens its day or month.
 */
export function NotificationBell() {
  const [open, setOpen] = useState(false)
  const buttonRef = useRef<HTMLButtonElement>(null)
  const rootRef = useRef<HTMLDivElement>(null)
  const headingRef = useRef<HTMLHeadingElement>(null)
  const queryClient = useQueryClient()
  const query = useQuery({
    queryKey: NOTIFICATIONS_KEY,
    queryFn: notificationsApi.get,
    refetchInterval: 60_000,
    refetchOnWindowFocus: true,
  })

  // Every write changes the list on screen first (a refetch in flight would overwrite it, so it is cancelled), then sync.
  const change = async (next: (data: Notifications) => Notifications) => {
    await queryClient.cancelQueries({ queryKey: NOTIFICATIONS_KEY })
    queryClient.setQueryData<Notifications>(NOTIFICATIONS_KEY, (current) => (current ? next(current) : current))
  }
  const sync = () => queryClient.invalidateQueries({ queryKey: NOTIFICATIONS_KEY })
  const markRead = useMutation({
    mutationFn: notificationsApi.markRead,
    onMutate: (key: NotificationKey) =>
      change((data) => ({ ...data, unreadCount: oneLess(data), items: withRead(data.items, (item) => item.teamId === key.teamId && item.month === key.month) })),
    onSettled: sync,
  })
  const markReminderRead = useMutation({
    mutationFn: notificationsApi.markReminderRead,
    onMutate: (key: ReminderKey) =>
      change((data) => ({ ...data, unreadCount: oneLess(data), reminders: withRead(data.reminders, (item) => item.entryId === key.entryId && item.date === key.date) })),
    onSettled: sync,
  })
  const markAllRead = useMutation({
    mutationFn: notificationsApi.markAllRead,
    onMutate: () => change((data) => ({ ...data, unreadCount: 0, items: withRead(data.items, () => true), reminders: withRead(data.reminders, () => true) })),
    onSettled: sync,
  })

  useEffect(() => {
    if (!open) return
    const onKeyDown = (event: KeyboardEvent) => {
      if (event.key !== 'Escape') return
      setOpen(false)
      buttonRef.current?.focus()
    }
    const onPointerDown = (event: MouseEvent) => {
      if (!rootRef.current?.contains(event.target as Node)) setOpen(false)
    }
    document.addEventListener('keydown', onKeyDown)
    document.addEventListener('mousedown', onPointerDown)
    return () => {
      document.removeEventListener('keydown', onKeyDown)
      document.removeEventListener('mousedown', onPointerDown)
    }
  }, [open])

  const data = query.data
  if (!data) return null
  const { items, reminders, unreadCount, totalCount } = data
  const rows: Row[] = [
    ...reminders.map((item) => ({
      key: `${item.entryId}:${item.date}`,
      text: `Reminder: ${reminderText(item)}`,
      to: `/my-calendar?month=${item.date.slice(0, 7)}&day=${item.date}`,
      read: item.read,
      markRead: () => markReminderRead.mutate(item),
    })),
    ...items.map((item) => ({
      key: `${item.teamId}:${item.month}`,
      text: `${item.teamName}: nobody is assigned in ${formatMonth(item.month)}`,
      to: `/scheduler?team=${item.teamId}&month=${item.month}`,
      read: item.read,
      markRead: () => markRead.mutate(item),
    })),
  ].sort((a, b) => Number(a.read) - Number(b.read))

  // The button disables itself as it works, which would drop focus to the page: it moves to the heading first.
  function markAll() {
    headingRef.current?.focus()
    markAllRead.mutate()
  }

  function follow(row: Row) {
    if (!row.read) row.markRead()
    setOpen(false)
  }

  return (
    <div className="bell" ref={rootRef}>
      <button
        ref={buttonRef}
        type="button"
        className="bell__button"
        aria-expanded={open}
        aria-controls={PANEL_ID}
        aria-label={unreadCount > 0 ? `Notifications, ${unreadCount} unread` : 'Notifications'}
        title="Notifications"
        onClick={() => setOpen((current) => !current)}
      >
        <BellIcon />
        {unreadCount > 0 && (
          <span className="bell__badge" aria-hidden="true">
            {unreadCount > 99 ? '99+' : unreadCount}
          </span>
        )}
      </button>
      <Presence>
        {open && (
          <Panel>
            <div className="bell__head">
              <h2 className="bell__title" ref={headingRef} tabIndex={-1}>
                Notifications
              </h2>
              <button type="button" className="bell__mark-all" disabled={unreadCount === 0 || markAllRead.isPending} onClick={markAll}>
                Mark all as read
              </button>
            </div>
            {rows.length === 0 ? (
              <div className="bell__empty">
                <EyeOffIcon />
                <p>No new notifications</p>
              </div>
            ) : (
              <ul className="bell__list">
                {rows.map((row) => (
                  <li key={row.key} className={row.read ? 'bell__item' : 'bell__item bell__item--unread'}>
                    <Link to={row.to} className="bell__link" onClick={() => follow(row)}>
                      <span className="bell__dot" aria-hidden="true" />
                      <span>
                        {row.text}
                        {/* Shading is not the only cue: screen readers hear it too. */}
                        {!row.read && <span className="sr-only"> (unread)</span>}
                      </span>
                    </Link>
                  </li>
                ))}
              </ul>
            )}
            {totalCount > rows.length && <p className="muted bell__more">{`Showing the first ${rows.length} of ${totalCount}`}</p>}
          </Panel>
        )}
      </Presence>
    </div>
  )
}

/** Grows from the bell (see .bell__panel in global.css). */
function Panel({ children }: { children: ReactNode }) {
  const ref = useRef<HTMLDivElement>(null)
  const closing = useClosing(ref)
  return (
    <div ref={ref} id={PANEL_ID} className={closing ? 'bell__panel bell__panel--closing' : 'bell__panel'} role="region" aria-label="Notifications" inert={closing}>
      {children}
    </div>
  )
}
