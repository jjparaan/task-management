import '@testing-library/jest-dom/vitest'
import { cleanup, configure } from '@testing-library/react'
import { toast } from 'sonner'
import { afterEach, vi } from 'vitest'

// The default 1s is too short on a busy machine: the page can still be loading. It only matters when something is missing.
configure({ asyncUtilTimeout: 5_000 })

afterEach(() => {
  toast.dismiss() // the toast store outlives a render
  cleanup()
  vi.restoreAllMocks()
  localStorage.clear()
})
