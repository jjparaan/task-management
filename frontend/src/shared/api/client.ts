const TOKEN_KEY = 'tm.token'

export const tokenStore = {
  get: (): string | null => localStorage.getItem(TOKEN_KEY),
  set: (token: string): void => localStorage.setItem(TOKEN_KEY, token),
  clear: (): void => localStorage.removeItem(TOKEN_KEY),
}

export class ApiError extends Error {
  status: number
  errors: Record<string, string[]>
  /** Set when the server asks "are you sure?": the days (yyyy-MM-dd) whose assignments would be removed. Repeat the call with `confirm`. */
  confirmDates: string[] | null

  constructor(status: number, message: string, errors: Record<string, string[]> = {}, confirmDates: string[] | null = null) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.errors = errors
    this.confirmDates = confirmDates
  }
}

let unauthorizedHandler: (() => void) | null = null

/** Called after a 401 response to a request that carried a token (i.e. the session expired). */
export function setUnauthorizedHandler(handler: (() => void) | null): void {
  unauthorizedHandler = handler
}

type Query = Record<string, string | number | boolean | null | undefined>

interface Options {
  method?: 'GET' | 'POST' | 'PUT' | 'DELETE'
  body?: unknown
  query?: Query
}

function toQueryString(query?: Query): string {
  if (!query) return ''
  const params = new URLSearchParams()
  for (const [key, value] of Object.entries(query)) {
    if (value === undefined || value === null || value === '' || value === false) continue
    params.set(key, String(value))
  }
  const text = params.toString()
  return text ? `?${text}` : ''
}

export async function api<T>(path: string, options: Options = {}): Promise<T> {
  const headers: Record<string, string> = { Accept: 'application/json' }
  const token = tokenStore.get()
  if (token) headers.Authorization = `Bearer ${token}`

  let body: string | Blob | undefined
  if (options.body instanceof Blob) {
    // A file (a photo) goes as it is, under its own type.
    headers['Content-Type'] = options.body.type || 'application/octet-stream'
    body = options.body
  } else if (options.body !== undefined) {
    headers['Content-Type'] = 'application/json'
    body = JSON.stringify(options.body)
  }

  const response = await fetch(`/api${path}${toQueryString(options.query)}`, {
    method: options.method ?? 'GET',
    headers,
    body,
  })

  if (response.ok) {
    if (response.status === 204) return undefined as T
    return (await response.json()) as T
  }

  if (response.status === 401 && token) {
    tokenStore.clear()
    unauthorizedHandler?.()
  }

  const problem = (await response.json().catch(() => null)) as {
    title?: string
    errors?: Record<string, string[]>
    needsConfirmation?: boolean
    dates?: string[]
  } | null
  throw new ApiError(response.status, problem?.title ?? `Request failed (${response.status})`, problem?.errors ?? {}, problem?.needsConfirmation ? (problem.dates ?? []) : null)
}
