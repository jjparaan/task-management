import { toast } from 'sonner'

/**
 * The app's toasts, for the result of an action. Problems with a form or a page stay inline next to what needs fixing.
 * Success and warning fade; an error stays until it is closed.
 */
export const notify = {
  success: (message: string) => toast.success(message),
  warning: (message: string) => toast.warning(message, { duration: 8000, closeButton: true }),
  error: (message: string) => toast.error(message, { duration: Infinity, closeButton: true }),
}
