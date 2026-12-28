import { MonthShapes } from '@/shared/components/MonthShapes'
import { TableShapes } from '@/shared/components/Shapes'

const totals = [{ label: 'Name' }, { label: 'Days' }, { label: 'Weekends and holidays' }]

/** A team's month while it loads: its days, then the totals. */
export function CalendarShapes(props: { month: string; today: string; wide: boolean }) {
  return (
    <>
      <MonthShapes {...props} />
      <div className="stack cal-totals">
        <h2>Days per person</h2>
        <TableShapes columns={totals} />
      </div>
    </>
  )
}
