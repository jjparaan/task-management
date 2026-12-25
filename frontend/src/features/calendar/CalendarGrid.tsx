import { DayContent, DayCount } from './DayContent'
import { canOpen, dayClass, dayView } from './dayView'
import { WEEKDAYS, monthGrid, monthLabel } from './month'
import type { Calendar, CalendarDay, Plan } from './types'
import { formatDateOnly } from '@/shared/lib/format'

export interface CalendarViewProps {
  calendar: Calendar
  meId: string | undefined
  /** The plan being previewed, if any: its new and removed people are marked. */
  preview: Plan | null
  onOpenDay: (day: CalendarDay, opener: HTMLElement) => void
}

/** The month as a table of weeks, Monday first. For someone who can manage, each day's number is a button that fills its box. */
export function CalendarGrid({ calendar, meId, preview, onOpenDay }: CalendarViewProps) {
  const cells = monthGrid(calendar.month)
  const byDate = new Map(calendar.days.map((day) => [day.date, day]))
  const weeks = Array.from({ length: cells.length / 7 }, (_, week) => cells.slice(week * 7, week * 7 + 7))

  return (
    <table className="cal-grid" aria-label={`${calendar.teamName}, ${monthLabel(calendar.month)}`}>
      <thead>
        <tr>
          {WEEKDAYS.map((weekday) => (
            <th key={weekday} scope="col">
              <abbr title={weekday}>{weekday.slice(0, 3)}</abbr>
            </th>
          ))}
        </tr>
      </thead>
      <tbody>
        {weeks.map((week, index) => (
          <tr key={index}>
            {week.map((date, column) => {
              const day = date ? byDate.get(date) : undefined
              if (!day) return <td key={column} className="cal-day cal-day--blank" />
              const view = dayView(day, calendar, meId, preview)
              const number = Number(day.date.slice(8))
              return (
                <td key={column} className={dayClass(day, calendar, view.isMine, 'cal-day')} aria-current={day.date === calendar.today ? 'date' : undefined}>
                  <div className="cal-day__head">
                    {canOpen(day, calendar, preview) ? (
                      <button type="button" className="cal-day__open" aria-label={`Change ${formatDateOnly(day.date)}`} onClick={(event) => onOpenDay(day, event.currentTarget)}>
                        {number}
                      </button>
                    ) : (
                      <span className="cal-day__number">{number}</span>
                    )}
                    {day.date === calendar.today && <span className="cal-tag cal-tag--today">Today</span>}
                    <DayCount view={view} />
                  </div>
                  <DayContent holiday={day.holiday} view={view} />
                </td>
              )
            })}
          </tr>
        ))}
      </tbody>
    </table>
  )
}
