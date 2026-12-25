/** Whether `text` contains what was typed, ignoring case and outer spaces; an empty box matches everything. */
export const matches = (text: string | null | undefined, typed: string): boolean =>
  (text ?? '').toLowerCase().includes(typed.trim().toLowerCase())
