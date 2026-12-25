import type { HTMLAttributes } from 'react'
import type { DayPerson, DayView } from './dayView'

const countTitle = { short: 'Fewer people than needed', full: 'As many people as needed', over: 'More people than needed' }
const countClass = { short: 'badge badge--warn', full: 'badge badge--good', over: 'badge cal-count--over' }

/** The "1 of 2" beside a day's number. */
export function DayCount({ view }: { view: DayView }) {
  if (!view.count) return null
  return (
    <span className={`cal-count ${countClass[view.count.status]}`} title={countTitle[view.count.status]}>
      {view.count.text}
      {view.count.status === 'over' && <span className="sr-only"> (more than needed)</span>}
    </span>
  )
}

/** What a day holds, the same in the month grid and in the phone's list: the holiday, the people and who is off. */
export function DayContent({ holiday, view, personProps }: { holiday: string | null; view: DayView; personProps?: (person: DayPerson) => HTMLAttributes<HTMLLIElement> }) {
  return (
    <>
      {holiday && <p className="cal-holiday">{holiday}</p>}
      {view.people.length > 0 && (
        <ul className="cal-people">
          {view.people.map((person) => {
            const { className, ...props } = personProps?.(person) ?? {}
            const names = ['cal-person', `cal-person--${person.state}`, person.mine && 'cal-person--mine', className]
            return (
              <li key={`${person.state}-${person.id}`} {...props} className={names.filter(Boolean).join(' ')}>
                <span className="cal-person__name">{person.name}</span>
                {person.mine && <span className="cal-tag">You</span>}
                {person.state === 'new' && <span className="cal-tag">New</span>}
                {person.state === 'removed' && <span className="cal-tag">Removed</span>}
              </li>
            )
          })}
        </ul>
      )}
      {view.leave.length > 0 && <p className="cal-off cal-off--leave">Unexpected leave: {view.leave.join(', ')}</p>}
      {view.off.length > 0 && <p className="cal-off">Off: {view.off.join(', ')}</p>}
    </>
  )
}
