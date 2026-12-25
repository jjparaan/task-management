import { render } from '@testing-library/react'
import type { ReactElement } from 'react'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { App } from '@/app/App'
import { AppProviders } from '@/app/AppProviders'

/** Renders the whole application (providers + routes) at the given URL. */
export function renderApp(url = '/') {
  return render(
    <AppProviders>
      <MemoryRouter initialEntries={[url]}>
        <App />
      </MemoryRouter>
    </AppProviders>,
  )
}

/** Renders a single element at a route (useful for components that need route params). */
export function renderRoute(element: ReactElement, { path = '/', url = path }: { path?: string; url?: string } = {}) {
  return render(
    <AppProviders>
      <MemoryRouter initialEntries={[url]}>
        <Routes>
          <Route path={path} element={element} />
        </Routes>
      </MemoryRouter>
    </AppProviders>,
  )
}
