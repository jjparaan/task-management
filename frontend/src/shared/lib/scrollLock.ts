let locks = 0
let previous = { overflow: '', paddingRight: '' }

/**
 * Stops the page behind an overlay (dialog, drawer) from scrolling. Returns the function that releases this lock;
 * the previous styles are put back once every lock has been released, so overlapping overlays cannot clobber each other.
 * The room of the scrollbar that goes away is kept, so the page behind does not jump sideways.
 */
export function lockBodyScroll(): () => void {
  if (locks === 0) {
    const { style } = document.body
    const scrollbar = window.innerWidth - document.documentElement.clientWidth
    previous = { overflow: style.overflow, paddingRight: style.paddingRight }
    style.overflow = 'hidden'
    if (scrollbar > 0 && document.documentElement.clientWidth > 0) style.paddingRight = `${scrollbar}px`
  }
  locks += 1
  let released = false
  return () => {
    if (released) return
    released = true
    locks -= 1
    if (locks === 0) Object.assign(document.body.style, previous)
  }
}
