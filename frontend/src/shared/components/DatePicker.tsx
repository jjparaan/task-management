import { useEffect, useId, useRef, useState } from 'react'
import type { KeyboardEvent, ReactNode, RefObject } from 'react'
import { Presence, useClosing } from './Presence'
import { formatDateOnly } from '@/shared/lib/format'

const WEEKDAYS = ['Mo', 'Tu', 'We', 'Th', 'Fr', 'Sa', 'Su']
const monthTitle = new Intl.DateTimeFormat('en-US', { month: 'long', year: 'numeric', timeZone: 'UTC' })
const dayName = new Intl.DateTimeFormat('en-US', { month: 'long', day: 'numeric', year: 'numeric', timeZone: 'UTC' })

// Calendar days are yyyy-MM-dd strings, built and read as UTC so they never shift a day with the viewer's time zone.
const toDate = (iso: string) => new Date(`${iso}T00:00:00Z`)
const toIso = (date: Date) => date.toISOString().slice(0, 10)
/** 0 for Monday to 6 for Sunday: weeks start on Monday, as on the calendar. */
const weekdayIndex = (iso: string) => (toDate(iso).getUTCDay() + 6) % 7
const addDays = (iso: string, days: number) => {
  const date = toDate(iso)
  date.setUTCDate(date.getUTCDate() + days)
  return toIso(date)
}
/** The same day number `months` later, or the last day of that month when it is shorter. */
const addMonths = (iso: string, months: number) => {
  const date = toDate(iso)
  const day = date.getUTCDate()
  date.setUTCDate(1)
  date.setUTCMonth(date.getUTCMonth() + months)
  const lastDay = new Date(Date.UTC(date.getUTCFullYear(), date.getUTCMonth() + 1, 0)).getUTCDate()
  date.setUTCDate(Math.min(day, lastDay))
  return toIso(date)
}

interface Props {
  /** Id of the button, so a `<label htmlFor>` can name it. */
  id: string
  /** Id of that label; the button's name is the label followed by the chosen date. */
  labelId: string
  /** The chosen day (yyyy-MM-dd) or '' for none. */
  value: string
  onChange: (value: string) => void
  /** Earliest and latest day that can be picked (yyyy-MM-dd). */
  min?: string
  max?: string
  /** Today (yyyy-MM-dd): ringed in the grid, with a button that picks it when it is allowed. */
  today?: string
  /** The day (yyyy-MM-dd) whose month opens while nothing is chosen; today's when left out. */
  openOn?: string
  /** Show the calendar straight away. */
  defaultOpen?: boolean
  buttonRef?: RefObject<HTMLButtonElement | null>
}

/**
 * A themed month calendar in place of the browser's own date popup (which CSS cannot style). The calendar opens under the
 * button, in the flow of the page. Arrow keys move by day and week, PageUp/PageDown by month, Home/End to the week's
 * ends, Escape closes it.
 */
export function DatePicker({ id, labelId, value, onChange, min, max, today, openOn, defaultOpen = false, buttonRef }: Props) {
  const valueId = useId()
  const [open, setOpen] = useState(defaultOpen)
  const [cursor, setCursor] = useState(() => clamp(value || openOn || today || min || toIso(new Date())))
  const root = useRef<HTMLDivElement>(null)
  const ownButton = useRef<HTMLButtonElement>(null)
  const trigger = buttonRef ?? ownButton
  const focusDay = useRef(defaultOpen)

  function clamp(day: string) {
    if (min && day < min) return min
    if (max && day > max) return max
    return day
  }

  // Keyboard moves and opening put focus on the day the cursor is on.
  useEffect(() => {
    if (open && focusDay.current) {
      focusDay.current = false
      root.current?.querySelector<HTMLButtonElement>(`[data-date="${cursor}"]`)?.focus()
    }
  }, [open, cursor])

  const openCalendar = () => {
    setCursor(clamp(value || openOn || today || min || toIso(new Date())))
    focusDay.current = true
    setOpen(true)
  }
  const closeCalendar = (returnFocus: boolean) => {
    setOpen(false)
    if (returnFocus) trigger.current?.focus()
  }
  const move = (day: string) => {
    focusDay.current = true
    setCursor(clamp(day))
  }

  const first = `${cursor.slice(0, 8)}01`
  const leading = weekdayIndex(first)
  const daysInMonth = new Date(Date.UTC(Number(cursor.slice(0, 4)), Number(cursor.slice(5, 7)), 0)).getUTCDate()
  const canGoBack = !min || addDays(first, -1) >= min
  const canGoForward = !max || addMonths(first, 1) <= max

  function onKeyDown(event: KeyboardEvent) {
    const keys: Record<string, string> = {
      ArrowLeft: addDays(cursor, -1),
      ArrowRight: addDays(cursor, 1),
      ArrowUp: addDays(cursor, -7),
      ArrowDown: addDays(cursor, 7),
      Home: addDays(cursor, -weekdayIndex(cursor)),
      End: addDays(cursor, 6 - weekdayIndex(cursor)),
      PageUp: addMonths(cursor, -1),
      PageDown: addMonths(cursor, 1),
    }
    if (event.key === 'Escape') {
      event.preventDefault()
      event.stopPropagation()
      closeCalendar(true)
    } else if (event.key in keys && (event.target as HTMLElement).dataset.date) {
      event.preventDefault()
      move(keys[event.key])
    }
  }

  return (
    <div
      ref={root}
      className="datepicker"
      onBlur={(event) => {
        // Leaving the picker (a click elsewhere or Tab out) closes the calendar.
        if (!root.current?.contains(event.relatedTarget as Node | null)) setOpen(false)
      }}
    >
      <button
        id={id}
        ref={trigger}
        type="button"
        className="datepicker__button"
        aria-haspopup="dialog"
        aria-expanded={open}
        aria-labelledby={`${labelId} ${valueId}`}
        onClick={() => (open ? closeCalendar(false) : openCalendar())}
      >
        <span id={valueId} className={value ? undefined : 'muted'}>
          {value ? formatDateOnly(value) : 'Pick a date'}
        </span>
        <svg className="datepicker__icon" viewBox="0 0 24 24" width="20" height="20" aria-hidden="true" focusable="false">
          <path
            d="M7 3v3M17 3v3M4 9h16M5 5h14a1 1 0 0 1 1 1v13a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1V6a1 1 0 0 1 1-1Z"
            fill="none"
            stroke="currentColor"
            strokeWidth="1.8"
            strokeLinecap="round"
          />
        </svg>
      </button>
      <Presence>
        {open && (
          <Popup onKeyDown={onKeyDown}>
            <div className="datepicker__head">
              <button
                type="button"
                className="datepicker__nav"
                aria-label="Previous month"
                disabled={!canGoBack}
                onClick={() => setCursor(clamp(addMonths(first, -1)))}
              >
                ‹
              </button>
              <span className="datepicker__title" aria-live="polite">
                {monthTitle.format(toDate(first))}
              </span>
              <button
                type="button"
                className="datepicker__nav"
                aria-label="Next month"
                disabled={!canGoForward}
                onClick={() => setCursor(clamp(addMonths(first, 1)))}
              >
                ›
              </button>
              {today && clamp(today) === today && (
                <button
                  type="button"
                  className="datepicker__today"
                  onClick={() => {
                    onChange(today)
                    closeCalendar(true)
                  }}
                >
                  Today
                </button>
              )}
            </div>
            <div className="datepicker__grid">
              {WEEKDAYS.map((weekday) => (
                <span key={weekday} className="datepicker__weekday" aria-hidden="true">
                  {weekday}
                </span>
              ))}
              {Array.from({ length: leading }, (_, index) => (
                <span key={`blank-${index}`} />
              ))}
              {Array.from({ length: daysInMonth }, (_, index) => {
                const day = addDays(first, index)
                const disabled = Boolean((min && day < min) || (max && day > max))
                return (
                  <button
                    key={day}
                    type="button"
                    className={`datepicker__day${day === today ? ' datepicker__day--today' : ''}`}
                    data-date={day}
                    aria-label={dayName.format(toDate(day))}
                    aria-pressed={day === value}
                    disabled={disabled}
                    tabIndex={day === cursor ? 0 : -1}
                    onClick={() => {
                      onChange(day)
                      closeCalendar(true)
                    }}
                  >
                    {index + 1}
                  </button>
                )
              })}
            </div>
          </Popup>
        )}
      </Presence>
    </div>
  )
}

/** Grows from the corner nearest its button (see .datepicker__popup in global.css). */
function Popup({ onKeyDown, children }: { onKeyDown: (event: KeyboardEvent) => void; children: ReactNode }) {
  const ref = useRef<HTMLDivElement>(null)
  const closing = useClosing(ref)
  return (
    <div
      ref={ref}
      role="dialog"
      aria-label="Choose a date"
      className={closing ? 'datepicker__popup datepicker__popup--closing' : 'datepicker__popup'}
      inert={closing}
      onKeyDown={onKeyDown}
      // Keep focus inside the picker when a click lands on its padding or the month name.
      onMouseDown={(event) => event.preventDefault()}
    >
      {children}
    </div>
  )
}
