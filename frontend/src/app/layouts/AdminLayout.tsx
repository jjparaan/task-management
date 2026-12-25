import { useEffect, useRef, useState } from 'react'
import type { KeyboardEvent as ReactKeyboardEvent } from 'react'
import { Link, Outlet, useLocation, useNavigate } from 'react-router-dom'
import { LOGIN_PATH, useAuth } from '@/features/auth'
import { NotificationBell } from '@/features/notifications'
import { AdminNavList } from './AdminNavList'
import { lockBodyScroll } from '@/shared/lib/scrollLock'
import { useMediaQuery } from '@/shared/lib/useMediaQuery'

/** Must match the breakpoint of the admin layout section in styles/global.css. */
const DESKTOP_QUERY = '(min-width: 900px)'
const SIDEBAR_ID = 'admin-sidebar'
const focusable = 'a[href], button:not([disabled])'

/** The three-bar icon of the Menu button (icon only: the button's aria-label names it). */
const MenuIcon = () => (
  <svg viewBox="0 0 24 24" width="20" height="20" aria-hidden="true" focusable="false">
    <path d="M4 6h16M4 12h16M4 18h16" stroke="currentColor" strokeWidth="2.25" strokeLinecap="round" fill="none" />
  </svg>
)

/** The cross of the Close menu button (icon only: the button's aria-label names it). */
const CloseIcon = () => (
  <svg viewBox="0 0 24 24" width="18" height="18" aria-hidden="true" focusable="false">
    <path d="M6 6l12 12M18 6L6 18" stroke="currentColor" strokeWidth="2.25" strokeLinecap="round" fill="none" />
  </svg>
)

/**
 * The app always navigates from a left sidebar, whatever the role. From 900px up it is a fixed column beside the
 * content; on narrower screens it is a drawer that a Menu button in the top bar slides in over a dimmed backdrop.
 */
export function AdminLayout() {
  const { user, logout } = useAuth()
  const navigate = useNavigate()
  const { pathname } = useLocation()
  const isDesktop = useMediaQuery(DESKTOP_QUERY)

  // The drawer remembers the page it was opened on, so any route change closes it without an effect.
  const [openedOn, setOpenedOn] = useState<string | null>(null)
  // Growing to a wide screen forgets an open drawer, so shrinking again starts closed.
  if (isDesktop && openedOn !== null) setOpenedOn(null)
  const open = !isDesktop && openedOn === pathname
  const closeMenu = () => setOpenedOn(null)

  const sidebarRef = useRef<HTMLElement>(null)
  const menuButtonRef = useRef<HTMLButtonElement>(null)
  const wasOpen = useRef(false)

  // Focus goes into the drawer when it opens and back to the Menu button when it closes.
  useEffect(() => {
    if (open) {
      wasOpen.current = true
      // The first thing in the menu that is showing: a link, or the button of a closed group.
      const items = Array.from(sidebarRef.current?.querySelectorAll<HTMLElement>('nav a[href], nav button') ?? [])
      items.find((item) => !item.closest('[hidden]'))?.focus()
    } else if (wasOpen.current) {
      wasOpen.current = false
      menuButtonRef.current?.focus()
    }
  }, [open])

  useEffect(() => {
    if (!open) return
    const unlockScroll = lockBodyScroll()
    const onKeyDown = (event: KeyboardEvent) => {
      if (event.key === 'Escape') {
        event.preventDefault()
        setOpenedOn(null)
      }
    }
    document.addEventListener('keydown', onKeyDown)
    return () => {
      document.removeEventListener('keydown', onKeyDown)
      unlockScroll()
    }
  }, [open])

  // Keep Tab inside the open drawer (the page behind it is covered by the backdrop).
  function trapTab(event: ReactKeyboardEvent<HTMLElement>) {
    if (event.key !== 'Tab' || !open) return
    const items = Array.from(event.currentTarget.querySelectorAll<HTMLElement>(focusable))
    if (items.length === 0) return
    const first = items[0]
    const last = items[items.length - 1]
    if (event.shiftKey && document.activeElement === first) {
      event.preventDefault()
      last.focus()
    } else if (!event.shiftKey && document.activeElement === last) {
      event.preventDefault()
      first.focus()
    }
  }

  return (
    <div className="admin-shell">
      <header className="admin-topbar">
        <Link to="/" className="brand">
          Task Management
        </Link>
        <div className="admin-topbar__actions">
          <NotificationBell />
          {!isDesktop && (
            <button
              ref={menuButtonRef}
              type="button"
              className="admin-menu-button"
              aria-expanded={open}
              aria-controls={SIDEBAR_ID}
              aria-label="Menu"
              title="Menu"
              onClick={() => setOpenedOn(open ? null : pathname)}
            >
              <MenuIcon />
            </button>
          )}
        </div>
      </header>

      <div className="admin-body">
        {open && <div className="admin-backdrop" data-testid="admin-backdrop" onClick={closeMenu} />}
        <aside
          id={SIDEBAR_ID}
          ref={sidebarRef}
          className="admin-sidebar"
          data-open={isDesktop ? undefined : open}
          // Closed on a narrow screen: out of the tab order and the accessibility tree. (From 900px up it is always shown.)
          hidden={!isDesktop && !open}
          onKeyDown={trapTab}
        >
          {!isDesktop && (
            <div className="admin-sidebar__head">
              <span className="admin-sidebar__title">Menu</span>
              <button type="button" className="admin-sidebar__close" aria-label="Close menu" title="Close menu" onClick={closeMenu}>
                <CloseIcon />
              </button>
            </div>
          )}
          <nav
            aria-label="Main"
            className="admin-nav"
            // Choosing a destination closes the drawer, even when it is the page already open (no route change then).
            onClick={(event) => {
              if (event.target instanceof Element && event.target.closest('a')) closeMenu()
            }}
          >
            <AdminNavList />
            <div className="admin-user">
              {user && (
                <>
                  <p className="admin-user__name">{user.fullName}</p>
                  <p className="admin-user__role">{user.roles.join(', ')}</p>
                </>
              )}
              <button
                type="button"
                className="admin-user__signout"
                onClick={() => {
                  logout()
                  navigate(LOGIN_PATH)
                }}
              >
                Sign out
              </button>
            </div>
          </nav>
        </aside>

        <main className="container page admin-content">
          <Outlet />
        </main>
      </div>
    </div>
  )
}
