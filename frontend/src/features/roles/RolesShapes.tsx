import { Shape } from '@/shared/components/Shapes'

const lines = (count: number) => Array.from({ length: count }, (_, index) => index)

/** The two cards of the Roles page while they load. */
export function RolesShapes() {
  return (
    <>
      <div className="row row--actions">
        <Shape kind="control" width="5.5rem" />
        <Shape kind="control" width="4.25rem" />
      </div>
      <div className="roles-layout">
        <div className="card roles-panel roles-list-card">
          <div className="roles-list">
            {lines(4).map((line) => (
              <div key={line} className="roles-shape">
                <Shape width="50%" />
                <Shape width="80%" />
              </div>
            ))}
          </div>
        </div>
        <div className="card roles-panel roles-detail">
          <div className="roles-detail__head">
            <div className="roles-shape">
              <Shape width="8rem" />
              <Shape width="4rem" />
            </div>
          </div>
          <div className="roles-detail__body">
            {lines(9).map((line) => (
              <div key={line} className="roles-shape">
                <Shape width="9rem" />
                <Shape width="70%" />
              </div>
            ))}
          </div>
        </div>
      </div>
    </>
  )
}
