import { afterEach, describe, expect, it, vi } from 'vitest'
import { jsonResponse, mockApi } from '@/shared/test/mockApi'
import { ApiError, api, setUnauthorizedHandler, tokenStore } from './client'

afterEach(() => setUnauthorizedHandler(null))

describe('api client', () => {
  it('calls /api with GET and drops empty query values', async () => {
    const mock = mockApi({ 'GET /api/things': () => [{ id: 1 }] })

    const result = await api<{ id: number }[]>('/things', {
      query: { search: 'abc', page: 2, categoryId: '', flag: false, none: undefined, nothing: null },
    })

    expect(result).toEqual([{ id: 1 }])
    expect(mock.calls[0].url.search).toBe('?search=abc&page=2')
    expect(mock.calls[0].headers.get('Authorization')).toBeNull()
  })

  it('sends the bearer token when signed in', async () => {
    tokenStore.set('jwt-1')
    const mock = mockApi({ 'GET /api/things': () => [] })

    await api('/things')

    expect(mock.calls[0].headers.get('Authorization')).toBe('Bearer jwt-1')
  })

  it('posts JSON bodies', async () => {
    const mock = mockApi({ 'POST /api/things': () => ({ ok: true }) })

    await api('/things', { method: 'POST', body: { a: 1 } })

    expect(mock.calls[0].method).toBe('POST')
    expect(mock.calls[0].headers.get('Content-Type')).toBe('application/json')
    expect(mock.calls[0].body).toEqual({ a: 1 })
  })

  it('sends a Blob body as it is, with its own type', async () => {
    const mock = mockApi({ 'PUT /api/things': () => ({ ok: true }) })
    const picture = new Blob(['bytes'], { type: 'image/jpeg' })

    await api('/things', { method: 'PUT', body: picture })

    expect(mock.calls[0].headers.get('Content-Type')).toBe('image/jpeg')
    expect(mock.calls[0].body).toBe(picture)
  })

  it('throws ApiError carrying the status, title and field errors', async () => {
    mockApi({
      'POST /api/things': () => jsonResponse(400, { title: 'Bad input', errors: { sku: ['Taken'] } }),
    })

    const error = await api('/things', { method: 'POST', body: {} }).catch((e: unknown) => e)

    expect(error).toBeInstanceOf(ApiError)
    expect(error).toMatchObject({ status: 400, message: 'Bad input', errors: { sku: ['Taken'] } })
  })

  it('falls back to a generic message when the error body is not JSON', async () => {
    mockApi({ 'GET /api/things': () => new Response('boom', { status: 500 }) })

    await expect(api('/things')).rejects.toMatchObject({ status: 500, message: 'Request failed (500)' })
  })

  it('clears the token and notifies the handler on 401 when a token was sent', async () => {
    tokenStore.set('expired')
    const handler = vi.fn()
    setUnauthorizedHandler(handler)
    mockApi({ 'GET /api/things': () => jsonResponse(401, {}) })

    await expect(api('/things')).rejects.toMatchObject({ status: 401 })

    expect(tokenStore.get()).toBeNull()
    expect(handler).toHaveBeenCalledTimes(1)
  })

  it('does not notify on 401 when no token was sent (for example a failed login)', async () => {
    const handler = vi.fn()
    setUnauthorizedHandler(handler)
    mockApi({ 'POST /api/auth/login': () => jsonResponse(401, { title: 'Invalid username or password.' }) })

    await expect(api('/auth/login', { method: 'POST', body: {} })).rejects.toMatchObject({
      status: 401,
      message: 'Invalid username or password.',
    })

    expect(handler).not.toHaveBeenCalled()
  })

  it('returns undefined for 204 responses', async () => {
    mockApi({ 'DELETE /api/things': () => new Response(null, { status: 204 }) })

    await expect(api('/things', { method: 'DELETE' })).resolves.toBeUndefined()
  })
})
