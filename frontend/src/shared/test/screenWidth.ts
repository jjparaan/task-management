import { vi } from 'vitest'

/** Pretends the screen is a phone: every min-width media query fails. Undo with `vi.unstubAllGlobals()`. */
export const stubPhone = () =>
  vi.stubGlobal('matchMedia', () => ({ matches: false, addEventListener: () => {}, removeEventListener: () => {} }))
