import type { HTMLAttributes } from 'react'
import { repeatLabels } from './entries'
import { MarkIcon } from './MarkIcon'
import type { MyDay, MyEntry } from './types'
import { formatTime } from '@/shared/lib/format'

/** A day shows this many entries; its window has them all. */
const MAX_SHOWN = 5

/** An entry in one line: its icon, its time and its title. */
export function EntryLine({ entry }: { entry: MyEntry }) {
  return (
    <>
      <MarkIcon mark={entry.kind === 'Reminder' ? 'reminder' : 'note'} />
      <span className="sr-only">{entry.kind}: </span>
      <span className="my-entry__title">
        {entry.time && <span className="my-entry__time">{formatTime(entry.time)} </span>}
        {entry.title}
      </span>
      {entry.repeat !== 'None' && (
        <span className="my-entry__repeat" title={repeatLabels[entry.repeat]}>
          <MarkIcon mark="repeat" />
          <span className="sr-only">, {repeatLabels[entry.repeat].toLowerCase()}</span>
        </span>
      )}
    </>
  )
}

/** What comes from the Scheduler for this person: view only. */
export function SchedulerMarks({ day }: { day: MyDay }) {
  return (
    <>
      {day.teamName && (
        <li className="my-mark my-mark--assigned">
          <MarkIcon mark="assigned" />
          <span>Assigned: {day.teamName}</span>
        </li>
      )}
      {day.dayOff && (
        <li className="my-mark my-mark--off">
          <MarkIcon mark="off" />
          <span>Day off</span>
        </li>
      )}
    </>
  )
}

interface Props {
  day: MyDay
  entries: MyEntry[]
  onOpenEntry: (entry: MyEntry, opener: HTMLElement) => void
  entryProps?: (entry: MyEntry) => HTMLAttributes<HTMLButtonElement>
}

/** What a day holds, the same in the month grid and in the phone's list. */
export function MyDayContent({ day, entries, onOpenEntry, entryProps }: Props) {
  const more = entries.length - MAX_SHOWN
  return (
    <>
      {day.holiday && <p className="cal-holiday">{day.holiday}</p>}
      {(day.teamName || day.dayOff || entries.length > 0) && (
        <ul className="cal-people">
          <SchedulerMarks day={day} />
          {entries.slice(0, MAX_SHOWN).map((entry) => {
            const { className, ...props } = entryProps?.(entry) ?? {}
            return (
              <li key={entry.id}>
                <button
                  type="button"
                  title={entry.title}
                  {...props}
                  className={['my-entry', `my-entry--${entry.kind.toLowerCase()}`, className].filter(Boolean).join(' ')}
                  onClick={(event) => onOpenEntry(entry, event.currentTarget)}
                >
                  <EntryLine entry={entry} />
                </button>
              </li>
            )
          })}
        </ul>
      )}
      {more > 0 && <p className="my-more">{more} more</p>}
    </>
  )
}
