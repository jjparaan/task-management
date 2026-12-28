import { addMonths, monthLabel } from '@/shared/lib/month'

const Arrow = ({ back }: { back?: boolean }) => (
  <svg viewBox="0 0 24 24" width="20" height="20" aria-hidden="true" focusable="false">
    <path d={back ? 'M15 6l-6 6 6 6' : 'M9 6l6 6-6 6'} stroke="currentColor" strokeWidth="2.25" strokeLinecap="round" strokeLinejoin="round" fill="none" />
  </svg>
)

interface Props {
  /** The month on screen (yyyy-MM). */
  month: string
  thisMonth: string
  /** The last month that can be opened, once it is known. */
  lastMonth?: string
  onGo: (month: string) => void
}

/** The month's name between its arrows, with a way back to the current month. */
export function MonthNav({ month, thisMonth, lastMonth, onGo }: Props) {
  return (
    <div className="cal-toolbar__month">
      {/* First, so that the arrows stay where they are when it appears. */}
      {month !== thisMonth && (
        <button type="button" className="btn cal-toolbar__today" onClick={() => onGo(thisMonth)}>
          This month
        </button>
      )}
      <button type="button" className="btn cal-toolbar__arrow" aria-label="Previous month" title="Previous month" disabled={month <= '2000-01'} onClick={() => onGo(addMonths(month, -1))}>
        <Arrow back />
      </button>
      <h2 aria-live="polite">{monthLabel(month)}</h2>
      <button
        type="button"
        className="btn cal-toolbar__arrow"
        aria-label="Next month"
        title="Next month"
        disabled={lastMonth !== undefined && month >= lastMonth}
        onClick={() => onGo(addMonths(month, 1))}
      >
        <Arrow />
      </button>
    </div>
  )
}
