import { useEffect, useRef } from 'react'
import type { CalendarViewProps } from './CalendarGrid'
import { DayContent, DayCount } from './DayContent'
import { canOpen, dayClass, dayView } from './dayView'
import { monthLabel } from '@/shared/lib/month'
import { formatDateOnly } from '@/shared/lib/format'

/** The month as a list of days, for a phone. Opens with today in view. */
export function CalendarDayList({ calendar, meId, preview, onOpenDay }: CalendarViewProps) {
  const todayRef = useRef<HTMLLIElement>(null)
  useEffect(() => {
    todayRef.current?.scrollIntoView?.({ block: 'center' })
  }, [calendar.teamId, calendar.month])

  return (
    <ul className="cal-list" aria-label={`${calendar.teamName}, ${monthLabel(calendar.month)}`}>
      {calendar.days.map((day) => {
        const view = dayView(day, calendar, meId, preview)
        const isToday = day.date === calendar.today
        return (
          <li
            key={day.date}
            ref={isToday ? todayRef : undefined}
            className={dayClass(day, calendar, view.isMine, 'cal-day cal-list__day')}
            aria-current={isToday ? 'date' : undefined}
          >
            <div className="cal-day__head">
              {canOpen(day, calendar, preview) ? (
                <button type="button" className="cal-day__open" aria-label={`Change ${formatDateOnly(day.date)}`} onClick={(event) => onOpenDay(day, event.currentTarget)}>
                  {formatDateOnly(day.date)}
                </button>
              ) : (
                <span className="cal-day__number">{formatDateOnly(day.date)}</span>
              )}
              {isToday && <span className="cal-tag cal-tag--today">Today</span>}
              <DayCount view={view} />
            </div>
            <DayContent holiday={day.holiday} view={view} />
          </li>
        )
      })}
    </ul>
  )
}
