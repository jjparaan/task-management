import { afterEach, describe, expect, it } from 'vitest'
import { lockBodyScroll } from './scrollLock'

afterEach(() => {
  document.body.style.overflow = ''
})

describe('lockBodyScroll', () => {
  it('hides page scrolling and puts the previous value back on release', () => {
    document.body.style.overflow = 'scroll'

    const release = lockBodyScroll()
    expect(document.body.style.overflow).toBe('hidden')
    release()

    expect(document.body.style.overflow).toBe('scroll')
  })

  it('stays locked until every overlay has released, and ignores a second release', () => {
    const first = lockBodyScroll()
    const second = lockBodyScroll()

    first()
    first()
    expect(document.body.style.overflow).toBe('hidden')
    second()

    expect(document.body.style.overflow).toBe('')
  })
})
