import { act, render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { afterEach, describe, expect, it } from 'vitest'
import type { Role } from '@/features/auth'
import { ProtectedRoute } from '@/features/auth'
import { AppProviders } from '../AppProviders'
import { signedIn } from '@/shared/test/auth'
import { mockApi } from '@/shared/test/mockApi'
import { AdminLayout } from './AdminLayout'

/** jsdom has no media queries, so a test says whether the viewport is wide (sidebar) or narrow (drawer). */
function stubViewport(initial: 'desktop' | 'mobile') {
  let matches = initial === 'desktop'
  const listeners = new Set<() => void>()
  Object.defineProperty(window, 'matchMedia', {
    configurable: true,
    writable: true,
    value: (query: string) => ({
      get matches() {
        return matches
      },
      media: query,
      addEventListener: (_type: string, listener: () => void) => listeners.add(listener),
      removeEventListener: (_type: string, listener: () => void) => listeners.delete(listener),
    }),
  })
  return {
    resize(to: 'desktop' | 'mobile') {
      matches = to === 'desktop'
      act(() => listeners.forEach((listener) => listener()))
    },
  }
}

afterEach(() => {
  delete (window as { matchMedia?: unknown }).matchMedia
  document.body.style.overflow = ''
})

function renderAdmin(role: Role, url = '/', fullName?: string, routes: Parameters<typeof mockApi>[0] = {}) {
  const api = mockApi({ ...signedIn(role, fullName), ...routes })
  const view = render(
    <AppProviders>
      <MemoryRouter initialEntries={[url]}>
        <Routes>
          <Route path="login" element={<p>Login page</p>} />
          <Route element={<ProtectedRoute />}>
            <Route element={<AdminLayout />}>
              <Route index element={<p>Home page</p>} />
              <Route path="scheduler" element={<p>Scheduler page</p>} />
              <Route path="teams" element={<p>Teams page</p>} />
              <Route path="users" element={<p>Users page</p>} />
            </Route>
          </Route>
        </Routes>
      </MemoryRouter>
    </AppProviders>,
  )
  return Object.assign(view, api)
}

const adminNav = () => screen.findByRole('navigation', { name: 'Main' })
const linkNames = (nav: HTMLElement) => within(nav).getAllByRole('link').map((link) => link.textContent)
const groupButton = (nav: HTMLElement, name: string) => within(nav).getByRole('button', { name })
/** Every link a role can reach, after opening each group. */
async function allLinkNames(user: ReturnType<typeof userEvent.setup>, nav: HTMLElement) {
  for (const button of within(nav).queryAllByRole('button', { expanded: false })) await user.click(button)
  return linkNames(nav)
}
const menuButton = () => screen.getByRole('button', { name: 'Menu' })
const sidebar = () => document.getElementById('admin-sidebar')!

describe('sidebar on a wide screen', () => {
  it.each([
    ['SuperAdmin', ['Scheduler', 'My Calendar', 'Teams', 'Holidays', 'Users', 'System Config', 'Roles', 'Audit log']],
    ['PM', ['Scheduler', 'My Calendar', 'Teams', 'Holidays', 'Users', 'Audit log']],
    ['Lead', ['Scheduler', 'My Calendar']],
    ['Member', ['Scheduler', 'My Calendar']],
  ] as const)('shows exactly the links a %s may use, in order, and a Sign out button', async (role, expected) => {
    const user = userEvent.setup()
    stubViewport('desktop')
    renderAdmin(role)

    const nav = await adminNav()

    expect(await allLinkNames(user, nav)).toEqual(expected)
    expect(within(nav).getByRole('button', { name: 'Sign out' })).toBeInTheDocument()
  })

  it('is always shown (no Menu button, nothing hidden) and puts the brand in the top bar', async () => {
    stubViewport('desktop')
    renderAdmin('Lead')

    await adminNav()

    expect(screen.queryByRole('button', { name: 'Menu' })).not.toBeInTheDocument()
    expect(sidebar()).not.toHaveAttribute('hidden')
    expect(screen.getByRole('link', { name: 'Task Management' })).toHaveAttribute('href', '/')
  })

  it('shows the signed-in user name and role at the bottom of the sidebar', async () => {
    stubViewport('desktop')
    renderAdmin('Lead', '/', 'Sam Santos')

    const nav = await adminNav()

    expect(within(nav).getByText('Sam Santos')).toBeInTheDocument()
    expect(within(nav).getByText('Lead')).toBeInTheDocument()
  })

  it('marks the current page with aria-current', async () => {
    stubViewport('desktop')
    renderAdmin('PM', '/teams')

    const nav = await adminNav()

    expect(within(nav).getByRole('link', { name: 'Teams' })).toHaveAttribute('aria-current', 'page')
    expect(within(nav).getByRole('link', { name: 'Scheduler' })).not.toHaveAttribute('aria-current')
  })

  it('keeps the page content next to the sidebar and works without matchMedia', async () => {
    renderAdmin('PM', '/scheduler') // no stub at all: treated as a wide screen

    const nav = await adminNav()

    expect(nav).toBeVisible()
    expect(screen.getByText('Scheduler page')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Menu' })).not.toBeInTheDocument()
  })

  it('signs out and returns to the login route', async () => {
    const user = userEvent.setup()
    stubViewport('desktop')
    renderAdmin('Lead')

    await user.click(within(await adminNav()).getByRole('button', { name: 'Sign out' }))

    expect(await screen.findByText('Login page')).toBeInTheDocument()
    expect(localStorage.getItem('tm.token')).toBeNull()
    expect(screen.queryByRole('navigation', { name: 'Main' })).not.toBeInTheDocument()
  })
})

describe('collapsible menu groups', () => {
  it('starts closed away from its pages and opens and closes on a click', async () => {
    const user = userEvent.setup()
    stubViewport('desktop')
    renderAdmin('PM', '/scheduler')
    const nav = await adminNav()
    const administration = groupButton(nav, 'Administration')

    expect(administration).toHaveAttribute('aria-expanded', 'false')
    expect(within(nav).queryByRole('link', { name: 'Teams' })).not.toBeInTheDocument()

    await user.click(administration)

    expect(administration).toHaveAttribute('aria-expanded', 'true')
    expect(within(nav).getByRole('link', { name: 'Teams' })).toHaveAttribute('href', '/teams')

    await user.click(administration)

    expect(administration).toHaveAttribute('aria-expanded', 'false')
    expect(within(nav).queryByRole('link', { name: 'Teams' })).not.toBeInTheDocument()
  })

  it('starts open on one of its pages, and lets it be collapsed and reopened', async () => {
    const user = userEvent.setup()
    stubViewport('desktop')
    renderAdmin('PM', '/users')
    const nav = await adminNav()
    const button = groupButton(nav, 'Administration')

    expect(button).toHaveAttribute('aria-expanded', 'true')

    await user.click(button)

    expect(button).toHaveAttribute('aria-expanded', 'false')
    expect(within(nav).queryByRole('link', { name: 'Users' })).not.toBeInTheDocument()
    // Folded away, the heading still says where you are.
    expect(button).toHaveClass('admin-nav__group--current')

    await user.click(button)

    expect(within(nav).getByRole('link', { name: 'Users' })).toHaveAttribute('aria-current', 'page')
    expect(button).not.toHaveClass('admin-nav__group--current')
  })

  it('leaves an opened group open while moving between pages', async () => {
    const user = userEvent.setup()
    stubViewport('desktop')
    renderAdmin('PM', '/scheduler')
    const nav = await adminNav()

    await user.click(groupButton(nav, 'Administration'))
    await user.click(within(nav).getByRole('link', { name: 'Teams' }))
    await user.click(within(nav).getByRole('link', { name: 'Scheduler' }))

    expect(groupButton(nav, 'Administration')).toHaveAttribute('aria-expanded', 'true')
  })

  it('shows a plain link, not a group, when the role can use only one item of it', async () => {
    stubViewport('desktop')
    renderAdmin('Lead', '/', undefined, {
      'GET /api/auth/me': () => ({ id: 'u1', username: 'u', fullName: 'U', roles: ['Lead'], permissions: ['calendar_view', 'holidays'] }),
    })
    const nav = await adminNav()

    expect(linkNames(nav)).toEqual(['Scheduler', 'My Calendar', 'Holidays'])
    expect(within(nav).queryByRole('button', { name: 'Administration' })).not.toBeInTheDocument()
  })

  it('keeps the drawer open when a group is opened on a narrow screen', async () => {
    const user = userEvent.setup()
    stubViewport('mobile')
    renderAdmin('PM')
    await user.click(await screen.findByRole('button', { name: 'Menu' }))

    await user.click(screen.getByRole('button', { name: 'Administration' }))

    expect(menuButton()).toHaveAttribute('aria-expanded', 'true')
    expect(screen.getByRole('link', { name: 'Audit log' })).toBeInTheDocument()
  })
})

describe('menu drawer on a narrow screen', () => {
  it('starts closed: the Menu button is collapsed and no link is reachable', async () => {
    stubViewport('mobile')
    renderAdmin('PM')

    const button = await screen.findByRole('button', { name: 'Menu' })

    expect(button).toHaveAttribute('aria-expanded', 'false')
    expect(button).toHaveAttribute('aria-controls', 'admin-sidebar')
    expect(sidebar()).toHaveAttribute('hidden')
    expect(sidebar()).toHaveAttribute('data-open', 'false')
    expect(screen.queryByRole('navigation', { name: 'Main' })).not.toBeInTheDocument()
    expect(screen.queryByRole('link', { name: 'Scheduler' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Sign out' })).not.toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Task Management' })).toBeInTheDocument()
    expect(document.body.style.overflow).toBe('')
  })

  it('opens from the Menu button with the same links, moves focus in and locks body scroll', async () => {
    const user = userEvent.setup()
    stubViewport('mobile')
    renderAdmin('Lead')

    await user.click(await screen.findByRole('button', { name: 'Menu' }))

    expect(menuButton()).toHaveAttribute('aria-expanded', 'true')
    expect(sidebar()).not.toHaveAttribute('hidden')
    expect(sidebar()).toHaveAttribute('data-open', 'true')
    const nav = screen.getByRole('navigation', { name: 'Main' })
    expect(linkNames(nav)).toEqual(['Scheduler', 'My Calendar'])
    expect(within(nav).getByRole('button', { name: 'Sign out' })).toBeInTheDocument()
    expect(within(nav).getByRole('link', { name: 'Scheduler' })).toHaveFocus()
    expect(document.body.style.overflow).toBe('hidden')
  })

  it('closes when the Menu button is pressed again', async () => {
    const user = userEvent.setup()
    stubViewport('mobile')
    renderAdmin('Lead')

    await user.click(await screen.findByRole('button', { name: 'Menu' }))
    await user.click(menuButton())

    expect(menuButton()).toHaveAttribute('aria-expanded', 'false')
    expect(sidebar()).toHaveAttribute('hidden')
  })

  it('closes on Escape, returns focus to the Menu button and releases body scroll', async () => {
    const user = userEvent.setup()
    stubViewport('mobile')
    renderAdmin('PM')
    await user.click(await screen.findByRole('button', { name: 'Menu' }))

    await user.keyboard('{Escape}')

    expect(menuButton()).toHaveAttribute('aria-expanded', 'false')
    expect(sidebar()).toHaveAttribute('hidden')
    expect(screen.queryByRole('link', { name: 'Scheduler' })).not.toBeInTheDocument()
    expect(menuButton()).toHaveFocus()
    expect(document.body.style.overflow).toBe('')
  })

  it('closes when a link is chosen, navigates there and gives focus back to the Menu button', async () => {
    const user = userEvent.setup()
    stubViewport('mobile')
    renderAdmin('PM')
    await user.click(await screen.findByRole('button', { name: 'Menu' }))
    await user.click(screen.getByRole('button', { name: 'Administration' }))

    await user.click(within(screen.getByRole('navigation', { name: 'Main' })).getByRole('link', { name: 'Teams' }))

    expect(screen.getByText('Teams page')).toBeInTheDocument()
    expect(menuButton()).toHaveAttribute('aria-expanded', 'false')
    expect(sidebar()).toHaveAttribute('hidden')
    expect(menuButton()).toHaveFocus()
    expect(document.body.style.overflow).toBe('')
  })

  it('also closes when the link points at the page that is already open', async () => {
    const user = userEvent.setup()
    stubViewport('mobile')
    renderAdmin('PM', '/teams')
    await user.click(await screen.findByRole('button', { name: 'Menu' }))

    await user.click(within(screen.getByRole('navigation', { name: 'Main' })).getByRole('link', { name: 'Teams' }))

    expect(menuButton()).toHaveAttribute('aria-expanded', 'false')
  })

  it('closes on a backdrop click and with the Close menu button', async () => {
    const user = userEvent.setup()
    stubViewport('mobile')
    renderAdmin('PM')

    await user.click(await screen.findByRole('button', { name: 'Menu' }))
    await user.click(screen.getByTestId('admin-backdrop'))
    expect(menuButton()).toHaveAttribute('aria-expanded', 'false')
    expect(screen.queryByTestId('admin-backdrop')).not.toBeInTheDocument()
    expect(menuButton()).toHaveFocus()

    await user.click(menuButton())
    await user.click(screen.getByRole('button', { name: 'Close menu' }))
    expect(menuButton()).toHaveAttribute('aria-expanded', 'false')
    expect(menuButton()).toHaveFocus()
  })

  it('keeps Tab inside the open drawer', async () => {
    const user = userEvent.setup()
    stubViewport('mobile')
    renderAdmin('Lead')
    await user.click(await screen.findByRole('button', { name: 'Menu' }))
    const close = screen.getByRole('button', { name: 'Close menu' })
    const signOut = screen.getByRole('button', { name: 'Sign out' })

    signOut.focus()
    await user.tab()
    expect(close).toHaveFocus()
    await user.tab({ shift: true })
    expect(signOut).toHaveFocus()
  })

  it('releases body scroll when the layout unmounts while the drawer is open', async () => {
    const user = userEvent.setup()
    stubViewport('mobile')
    const view = renderAdmin('PM')
    await user.click(await screen.findByRole('button', { name: 'Menu' }))
    expect(document.body.style.overflow).toBe('hidden')

    view.unmount()

    expect(document.body.style.overflow).toBe('')
  })

  it('becomes the plain sidebar when the screen grows wide, and the drawer when it shrinks again', async () => {
    const user = userEvent.setup()
    const viewport = stubViewport('mobile')
    renderAdmin('PM')
    await user.click(await screen.findByRole('button', { name: 'Menu' }))

    viewport.resize('desktop')

    expect(screen.queryByRole('button', { name: 'Menu' })).not.toBeInTheDocument()
    expect(sidebar()).not.toHaveAttribute('hidden')
    expect(screen.queryByTestId('admin-backdrop')).not.toBeInTheDocument()
    expect(document.body.style.overflow).toBe('')

    viewport.resize('mobile')

    expect(menuButton()).toHaveAttribute('aria-expanded', 'false')
    expect(sidebar()).toHaveAttribute('hidden')
  })
})
