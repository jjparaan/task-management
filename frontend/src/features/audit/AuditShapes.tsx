import { Shape } from '@/shared/components/Shapes'

const headings = ['when', 'area', 'summary', 'person', 'toggle']

/** The log while it loads, in the classes of its rows: on a phone they turn into cards as the rows do. */
export function AuditShapes() {
  return (
    <table className="audit-grid">
      <thead>
        <tr className="shapes-head">
          {headings.map((heading) => (
            <th key={heading}>{heading !== 'toggle' && <Shape width="4rem" />}</th>
          ))}
        </tr>
      </thead>
      {Array.from({ length: 8 }, (_, row) => (
        <tbody key={row} className="audit-entry">
          <tr className="audit-entry__row">
            <td className="audit-entry__when">
              <Shape width="80%" />
            </td>
            <td className="audit-entry__area">
              <Shape kind="badge" width="4rem" />
            </td>
            <td className="audit-entry__summary">
              <Shape width={row % 2 === 0 ? '60%' : '45%'} />
            </td>
            <td className="audit-entry__person">
              <Shape width="70%" />
            </td>
            <td className="audit-entry__toggle">
              <Shape kind="control" width="44px" />
            </td>
          </tr>
        </tbody>
      ))}
    </table>
  )
}
