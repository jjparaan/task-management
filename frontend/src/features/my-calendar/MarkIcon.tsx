export type Mark = 'assigned' | 'off' | 'reminder' | 'note' | 'repeat'

const paths: Record<Mark, string> = {
  assigned: 'M12 12a4 4 0 1 0 0-8 4 4 0 0 0 0 8ZM4 20c.6-3.6 3.8-6 8-6s7.4 2.4 8 6',
  off: 'M12 20a8 8 0 1 0 0-16 8 8 0 0 0 0 16ZM6.5 17.5l11-11',
  reminder: 'M6 9a6 6 0 0 1 12 0c0 5 2 6 2 6H4s2-1 2-6M10 19a2 2 0 0 0 4 0',
  note: 'M5 4h14v11l-5 5H5zM14 20v-5h5M8.5 9h7M8.5 12.5h4',
  repeat: 'M4 11a7 7 0 0 1 12-4l3 3M19 5v5h-5M20 13a7 7 0 0 1-12 4l-3-3M5 19v-5h5',
}

/** So that nothing on the calendar is told apart by its color alone. */
export const MarkIcon = ({ mark }: { mark: Mark }) => (
  <svg className="my-icon" viewBox="0 0 24 24" width="14" height="14" aria-hidden="true" focusable="false">
    <path d={paths[mark]} fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" />
  </svg>
)
