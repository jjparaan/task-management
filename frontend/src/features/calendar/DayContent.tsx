import type { DayView } from './dayView'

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
export function DayContent({ holiday, view }: { holiday: string | null; view: DayView }) {
  return (
    <>
      {holiday && <p className="cal-holiday">{holiday}</p>}
      {view.people.length > 0 && (
        <ul className="cal-people">
          {view.people.map((person) => (
            <li key={`${person.state}-${person.id}`} className={`cal-person cal-person--${person.state}${person.mine ? ' cal-person--mine' : ''}`}>
              <span className="cal-person__name">{person.name}</span>
              {person.mine && <span className="cal-tag">You</span>}
              {person.state === 'new' && <span className="cal-tag">New</span>}
              {person.state === 'removed' && <span className="cal-tag">Removed</span>}
            </li>
          ))}
        </ul>
      )}
      {view.leave.length > 0 && <p className="cal-off cal-off--leave">Unexpected leave: {view.leave.join(', ')}</p>}
      {view.off.length > 0 && <p className="cal-off">Off: {view.off.join(', ')}</p>}
    </>
  )
}
