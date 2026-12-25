import { useState } from 'react'
import type { DragEvent, HTMLAttributes } from 'react'
import { DayContent, DayCount } from './DayContent'
import { canOpen, dayClass, dayView } from './dayView'
import type { DayPerson } from './dayView'
import type { Move, Picked } from './moves'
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

/** What dragging needs; left out for someone who may only look. */
export interface Moving {
  canPick: (picked: Picked) => boolean
  /** For a name that is held: why it cannot be dropped somewhere, or null. */
  check: (held: Picked) => (to: string, swapWith?: string) => string | null
  onMove: (move: Move) => void
}

/**
 * The month as a table of weeks, Monday first. For someone who can manage, each day's number is a button that fills its box, and
 * names can be dragged to another day or onto another name. The day's window does the same without dragging.
 */
export function CalendarGrid({ calendar, meId, preview, onOpenDay, moving }: CalendarViewProps & { moving?: Moving }) {
  const [held, setHeld] = useState<(Picked & { name: string }) | null>(null)
  const [over, setOver] = useState<{ date: string; swapWith?: string; name?: string } | null>(null)
  const refusal = held && moving ? moving.check(held) : null
  const letGo = () => {
    setHeld(null)
    setOver(null)
  }

  /** The person under the pointer (dropping there swaps), if any. */
  const personAt = (event: DragEvent) => (event.target instanceof Element ? event.target.closest<HTMLElement>('[data-person]') : null)

  const dayProps = (date: string): HTMLAttributes<HTMLTableCellElement> => {
    if (!held || !refusal) return {}
    const hover = (event: DragEvent) => {
      const person = date === held.from ? null : personAt(event)
      const swapWith = person?.dataset.person
      if (over?.date !== date || over.swapWith !== swapWith) setOver({ date, swapWith, name: person?.dataset.name })
      if (date === held.from || refusal(date, swapWith)) return
      event.preventDefault() // allows the drop
      event.dataTransfer.dropEffect = 'move'
    }
    return {
      // Both: a name let go as soon as it reaches a day has only had the first of them.
      onDragEnter: hover,
      onDragOver: hover,
      onDragLeave: (event) => {
        if (!event.currentTarget.contains(event.relatedTarget as Node | null)) setOver((now) => (now?.date === date ? null : now))
      },
      onDrop: (event) => {
        event.preventDefault()
        const swapWith = personAt(event)?.dataset.person
        letGo()
        if (date !== held.from && !refusal(date, swapWith)) moving!.onMove({ userId: held.userId, from: held.from, to: date, swapWith })
      },
    }
  }

  const personProps = (date: string, person: DayPerson): HTMLAttributes<HTMLLIElement> & { [data: `data-${string}`]: string } => {
    if (!moving || person.state === 'removed') return {}
    const target = { 'data-person': person.id, 'data-name': person.name }
    const swap = over?.date === date && over.swapWith === person.id && refusal?.(date, person.id) === null
    if (!moving.canPick({ userId: person.id, from: date })) return target
    return {
      ...target,
      className: ['cal-person--pick', held?.userId === person.id && held.from === date && 'cal-person--held', swap && 'cal-person--swap'].filter(Boolean).join(' '),
      draggable: true,
      // The name lies above the day's button, so it passes a click on.
      onClick: (event) => event.currentTarget.closest('td')?.querySelector<HTMLElement>('.cal-day__open')?.click(),
      onDragStart: (event) => {
        event.dataTransfer.effectAllowed = 'move'
        event.dataTransfer.setData('text/plain', person.name) // Firefox drags nothing without it
        setHeld({ userId: person.id, from: date, name: person.name })
      },
      onDragEnd: letGo,
    }
  }

  /** What would happen on this day if the name were dropped now. */
  const dropNote = (date: string) => {
    if (!held || !refusal || over?.date !== date || date === held.from) return null
    const problem = refusal(date, over.swapWith)
    return (
      <p className={problem ? 'cal-drop cal-drop--no' : 'cal-drop'} role="status">
        {problem ?? (over.swapWith ? `Swap with ${over.name}` : 'Move here')}
      </p>
    )
  }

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
                <td
                  key={column}
                  className={dayClass(day, calendar, view.isMine, ['cal-day', refusal && day.date !== held?.from && refusal(day.date) && 'cal-day--closed'].filter(Boolean).join(' '))}
                  aria-current={day.date === calendar.today ? 'date' : undefined}
                  {...dayProps(day.date)}
                >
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
                  <DayContent holiday={day.holiday} view={view} personProps={(person) => personProps(day.date, person)} />
                  {dropNote(day.date)}
                </td>
              )
            })}
          </tr>
        ))}
      </tbody>
    </table>
  )
}
