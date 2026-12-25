import { WEEKDAYS, monthGrid } from './month'
import { Shape, TableShapes } from '@/shared/components/Shapes'
import { formatDateOnly } from '@/shared/lib/format'

const totals = [{ label: 'Name' }, { label: 'Days' }, { label: 'Weekends and holidays' }]

/**
 * A month while it loads. Its dates are known, so they show at once and stay in place; only the names wait. The month before
 * is not kept on screen meanwhile: its days under the new month's title would be wrong.
 */
export function CalendarShapes({ month, today, wide }: { month: string; today: string; wide: boolean }) {
  const cells = monthGrid(month)
  const weeks = Array.from({ length: cells.length / 7 }, (_, week) => cells.slice(week * 7, week * 7 + 7))

  const dayClass = (date: string, column: number, base: string) =>
    [base, column > 4 && 'cal-day--special', date < today && 'cal-day--past', date === today && 'cal-day--today'].filter(Boolean).join(' ')
  const day = (date: string, column: number, title: string) => (
    <>
      <div className="cal-day__head">
        <span className="cal-day__number">{title}</span>
        {date === today && <span className="cal-tag cal-tag--today">Today</span>}
      </div>
      {column < 5 && (
        <ul className="cal-people">
          <li>
            <Shape kind="badge" width="80%" />
          </li>
          <li>
            <Shape kind="badge" width="65%" />
          </li>
        </ul>
      )}
    </>
  )

  return (
    <>
      {wide ? (
        <table className="cal-grid">
          <thead>
            <tr>
              {WEEKDAYS.map((weekday) => (
                <th key={weekday}>{weekday.slice(0, 3)}</th>
              ))}
            </tr>
          </thead>
          <tbody>
            {weeks.map((week, index) => (
              <tr key={index}>
                {week.map((date, column) => (
                  <td key={column} className={date ? dayClass(date, column, 'cal-day') : 'cal-day cal-day--blank'}>
                    {date && day(date, column, String(Number(date.slice(8))))}
                  </td>
                ))}
              </tr>
            ))}
          </tbody>
        </table>
      ) : (
        <ul className="cal-list">
          {cells.map(
            (date, index) =>
              date && (
                <li key={date} className={dayClass(date, index % 7, 'cal-day cal-list__day')}>
                  {day(date, index % 7, formatDateOnly(date))}
                </li>
              ),
          )}
        </ul>
      )}
      <div className="stack cal-totals">
        <h2>Days per person</h2>
        <TableShapes columns={totals} />
      </div>
    </>
  )
}
