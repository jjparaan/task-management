import { toast } from 'sonner'

/** One at a time: a newer one takes its place, and `endUndo` takes it away once undoing would overwrite something. */
const UNDO_ID = 'undo'

/**
 * The app's toasts, for the result of an action. Problems with a form or a page stay inline next to what needs fixing.
 * Success and warning fade; an error stays until it is closed.
 */
export const notify = {
  success: (message: string) => toast.success(message),
  warning: (message: string) => toast.warning(message, { duration: 8000, closeButton: true }),
  withUndo: (message: string, undo: () => void) => toast.success(message, { id: UNDO_ID, duration: 8000, action: { label: 'Undo', onClick: undo } }),
  endUndo: () => toast.dismiss(UNDO_ID),
  error: (message: string) => toast.error(message, { duration: Infinity, closeButton: true }),
}
