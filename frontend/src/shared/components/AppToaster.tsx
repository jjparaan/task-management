import { Toaster } from 'sonner'

/** Where toasts appear: bottom right (full width on a phone), clear of the bell and the menu. Colours are in global.css. */
export function AppToaster() {
  return <Toaster position="bottom-right" theme="light" containerAriaLabel="Messages" />
}
