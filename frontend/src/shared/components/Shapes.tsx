type Kind = 'text' | 'badge' | 'control'

/** One grey shape: a line of text, a badge, or a control (a button or an input). */
export function Shape({ kind = 'text', width }: { kind?: Kind; width: string }) {
  return <span className={`shape shape--${kind}`} style={{ width }} />
}

export interface ShapeColumn {
  label: string
  kind?: Kind
  className?: string
}

const widths = ['70%', '55%', '80%', '60%', '75%', '50%']

interface TableShapesProps {
  className?: string
  columns: ShapeColumn[]
  rows?: number
  /** Buttons at the end of each row. */
  actions?: number
}

/** The shape of a table that is loading, in the table's own classes: on a phone it turns into cards as the table does. */
export function TableShapes({ className = 'data-table', columns, rows = 5, actions = 0 }: TableShapesProps) {
  return (
    <table className={className}>
      <thead>
        <tr className="shapes-head">
          {columns.map((column) => (
            <th key={column.label} className={column.className}>
              <Shape width="4rem" />
            </th>
          ))}
          {actions > 0 && <th className="data-col--actions" />}
        </tr>
      </thead>
      <tbody>
        {Array.from({ length: rows }, (_, row) => (
          <tr key={row}>
            {columns.map(({ label, kind = 'text' }, column) => {
              const Cell = column === 0 ? 'th' : 'td'
              return (
                <Cell key={label} data-label={label}>
                  <Shape kind={kind} width={kind === 'control' ? '100%' : kind === 'badge' ? '4rem' : widths[(row + column) % widths.length]} />
                </Cell>
              )
            })}
            {actions > 0 && (
              <td className="data-cell--actions">
                <span className="row row--nowrap">
                  {Array.from({ length: actions }, (_, action) => (
                    <Shape key={action} kind="control" width="4rem" />
                  ))}
                </span>
              </td>
            )}
          </tr>
        ))}
      </tbody>
    </table>
  )
}
