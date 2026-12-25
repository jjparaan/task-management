import { vi } from 'vitest'

export interface MockRequest {
  url: URL
  method: string
  body: unknown
  headers: Headers
}

type Handler = (request: MockRequest) => unknown | Promise<unknown>

export function jsonResponse(status: number, body: unknown): Response {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'Content-Type': 'application/json' },
  })
}

/**
 * Replaces global fetch. Route keys look like "GET /api/catalog/products" (method + path, no query string).
 * A handler returns JSON data (sent as 200) or a Response (use jsonResponse for other statuses).
 * Any request without a matching route throws, so tests fail loudly on unexpected calls.
 */
export function mockApi(routes: Record<string, Handler>) {
  const calls: MockRequest[] = []

  vi.spyOn(globalThis, 'fetch').mockImplementation(async (input, init) => {
    const href = typeof input === 'string' ? input : input instanceof URL ? input.href : input.url
    const url = new URL(href, 'http://localhost')
    const method = (init?.method ?? 'GET').toUpperCase()
    const key = `${method} ${url.pathname}`
    const handler = routes[key]
    if (!handler) throw new Error(`Unmocked request: ${key}`)

    const request: MockRequest = {
      url,
      method,
      // A file body (a photo) is kept as it is; everything else the app sends is JSON.
      body: init?.body instanceof Blob ? init.body : init?.body ? JSON.parse(String(init.body)) : undefined,
      headers: new Headers(init?.headers),
    }
    calls.push(request)

    const result = await handler(request)
    return result instanceof Response ? result : jsonResponse(200, result)
  })

  return {
    calls,
    callsTo: (key: string) => calls.filter((call) => `${call.method} ${call.url.pathname}` === key),
  }
}
