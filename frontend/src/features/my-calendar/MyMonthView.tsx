import { useEffect, useRef } from 'react'
import type { HTMLAttributes } from 'react'
import { createPortal } from 'react-dom'
import { canDrag, dropProblem } from './entries'
import { MyDayContent } from './MyDayContent'
import type { MyDay, MyEntry, MyMonth } from './types'
import { formatDateOnly } from '@/shared/lib/format'
import { WEEKDAYS, monthGrid, monthLabel } from '@/shared/lib/month'
import { useDayDrag } from '@/shared/lib/useDayDrag'

interface Props {
  data: MyMonth
  onOpenDay: (date: string, opener: HTMLElement) => void
  onOpenEntry: (entry: MyEntry, opener: HTMLElement) => void
}

const dayClass = (day: MyDay, today: string, base: string) =>
  [base, (day.isWeekend || day.holiday) && 'cal-day--special', day.date < today && 'cal-day--past', day.date === today && 'cal-day--today'].filter(Boolean).join(' ')

function DayHead({ day, today, title, onOpenDay }: { day: MyDay; today: string; title: string; onOpenDay: Props['onOpenDay'] }) {
  return (
    <div className="cal-day__head">
      <button type="button" className="cal-day__open" aria-label={`Open ${formatDateOnly(day.date)}`} onClick={(event) => onOpenDay(day.date, event.currentTarget)}>
        {title}
      </button>
      {day.date === today && <span className="cal-tag cal-tag--today">Today</span>}
    </div>
  )
}

const entriesOn = ({ entries }: MyMonth, date: string) => entries.filter((entry) => entry.date === date)

/** The month as a table of weeks, Monday first. Entries can be dragged to another day; their window changes the date without dragging. */
export function MyMonthGrid({ data, onOpenDay, onOpenEntry, onMove }: Props & { onMove: (entry: MyEntry, to: string) => void }) {
  const { today } = data
  const { held, over, ghost, onPress } = useDayDrag<{ name: string; entry: MyEntry }>(({ entry }, { date }) => {
    if (date !== entry.date && !dropProblem(entry, date, today)) onMove(entry, date)
  })

  const entryProps = (entry: MyEntry): HTMLAttributes<HTMLButtonElement> =>
    canDrag(entry, today)
      ? { className: held?.entry.id === entry.id ? 'my-entry--pick cal-person--held' : 'my-entry--pick', onPointerDown: (event) => onPress(event, { name: entry.title, entry }) }
      : {}

  const cells = monthGrid(data.month)
  const byDate = new Map(data.days.map((day) => [day.date, day]))
  const weeks = Array.from({ length: cells.length / 7 }, (_, week) => cells.slice(week * 7, week * 7 + 7))

  return (
    <>
      <table className="cal-grid" aria-label={`My Calendar, ${monthLabel(data.month)}`}>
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
                const problem = held && day.date !== held.entry.date ? dropProblem(held.entry, day.date, today) : null
                return (
                  <td key={column} className={dayClass(day, today, problem ? 'cal-day cal-day--closed' : 'cal-day')} aria-current={day.date === today ? 'date' : undefined} data-date={day.date}>
                    <DayHead day={day} today={today} title={String(Number(day.date.slice(8)))} onOpenDay={onOpenDay} />
                    <MyDayContent day={day} entries={entriesOn(data, day.date)} onOpenEntry={onOpenEntry} entryProps={entryProps} />
                    {held && over?.date === day.date && day.date !== held.entry.date && (
                      <p className={problem ? 'cal-drop cal-drop--no' : 'cal-drop'} role="status">
                        {problem ?? 'Move here'}
                      </p>
                    )}
                  </td>
                )
              })}
            </tr>
          ))}
        </tbody>
      </table>
      {held &&
        createPortal(
          <div ref={ghost} className="cal-ghost" aria-hidden="true">
            {held.name}
          </div>,
          document.body,
        )}
    </>
  )
}

/** The month as a list of days, for a phone. Opens with today in view. */
export function MyDayList({ data, onOpenDay, onOpenEntry }: Props) {
  const todayRef = useRef<HTMLLIElement>(null)
  useEffect(() => {
    todayRef.current?.scrollIntoView?.({ block: 'center' })
  }, [data.month])

  return (
    <ul className="cal-list" aria-label={`My Calendar, ${monthLabel(data.month)}`}>
      {data.days.map((day) => (
        <li key={day.date} ref={day.date === data.today ? todayRef : undefined} className={dayClass(day, data.today, 'cal-day cal-list__day')} aria-current={day.date === data.today ? 'date' : undefined}>
          <DayHead day={day} today={data.today} title={formatDateOnly(day.date)} onOpenDay={onOpenDay} />
          <MyDayContent day={day} entries={entriesOn(data, day.date)} onOpenEntry={onOpenEntry} />
        </li>
      ))}
    </ul>
  )
}
