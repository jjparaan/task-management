let locks = 0
let previousOverflow = ''

/**
 * Stops the page behind an overlay (dialog, drawer) from scrolling. Returns the function that releases this lock;
 * the previous `overflow` is put back once every lock has been released, so overlapping overlays cannot clobber each other.
 */
export function lockBodyScroll(): () => void {
  if (locks === 0) {
    previousOverflow = document.body.style.overflow
    document.body.style.overflow = 'hidden'
  }
  locks += 1
  let released = false
  return () => {
    if (released) return
    released = true
    locks -= 1
    if (locks === 0) document.body.style.overflow = previousOverflow
  }
}
