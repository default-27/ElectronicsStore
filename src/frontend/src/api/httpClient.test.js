import { beforeEach, describe, expect, it, vi } from 'vitest'
import { CSRF, json, mockApi } from '../test/mockApi.js'
import { ApiError, apiRequest, clearCsrfToken, describeError, onSessionExpired } from './httpClient.js'

describe('apiRequest', () => {
  beforeEach(() => clearCsrfToken())

  it('prefixes the API base path, sends cookies same-origin and returns parsed JSON', async () => {
    const calls = mockApi({ 'GET /api/things': () => json(200, { ok: true }) })

    await expect(apiRequest('/things')).resolves.toEqual({ ok: true })
    expect(calls).toHaveLength(1)
    expect(calls[0].init.credentials).toBe('same-origin')
    expect(calls[0].init.headers['X-CSRF-TOKEN']).toBeUndefined()
  })

  it('fetches a CSRF token once and sends it on unsafe requests with a JSON body', async () => {
    const calls = mockApi({ ...CSRF, 'POST /api/things': () => json(201, { id: 1 }) })

    await apiRequest('/things', { method: 'POST', body: { name: 'x' } })
    await apiRequest('/things', { method: 'POST', body: { name: 'y' } })

    const posts = calls.filter((c) => c.key === 'POST /api/things')
    expect(calls.filter((c) => c.key === 'GET /api/accounts/csrf')).toHaveLength(1)
    expect(posts[0].init.headers['X-CSRF-TOKEN']).toBe('csrf-1')
    expect(posts[0].init.body).toBe('{"name":"x"}')
    expect(posts[0].init.headers['Content-Type']).toBe('application/json')
  })

  it('refetches the CSRF token once when the server rejects it', async () => {
    const calls = mockApi({
      'GET /api/accounts/csrf': [() => json(200, { token: 'stale' }), () => json(200, { token: 'fresh' })],
      'POST /api/things': [() => json(400, { code: 'csrf_invalid' }), () => json(204)],
    })

    await expect(apiRequest('/things', { method: 'POST' })).resolves.toBeNull()

    const posts = calls.filter((c) => c.key === 'POST /api/things')
    expect(posts.map((p) => p.init.headers['X-CSRF-TOKEN'])).toEqual(['stale', 'fresh'])
  })

  it('refreshes an expired session once and retries the request', async () => {
    const calls = mockApi({
      'GET /api/accounts/profile': [() => json(401, {}), () => json(200, { firstName: 'Jane' })],
      'POST /api/accounts/refresh': () => json(200, { userId: 'u1' }),
    })

    await expect(apiRequest('/accounts/profile')).resolves.toEqual({ firstName: 'Jane' })
    expect(calls.map((c) => c.key)).toEqual(['GET /api/accounts/profile', 'POST /api/accounts/refresh', 'GET /api/accounts/profile'])
    expect(calls[1].init.headers['X-CSRF-TOKEN']).toBeUndefined()
  })

  it('reports an ended session when refresh fails', async () => {
    mockApi({
      'GET /api/accounts/profile': () => json(401, { title: 'Unauthorized' }),
      'POST /api/accounts/refresh': () => json(401, { code: 'session_invalid' }),
    })
    const listener = vi.fn()
    const unsubscribe = onSessionExpired(listener)

    const error = await apiRequest('/accounts/profile').catch((e) => e)
    unsubscribe()

    expect(error).toBeInstanceOf(ApiError)
    expect(error.status).toBe(401)
    expect(listener).toHaveBeenCalledOnce()
  })

  it('does not try to refresh when a login is rejected', async () => {
    const calls = mockApi({ ...CSRF, 'POST /api/accounts/login': () => json(401, { code: 'invalid_credentials', detail: 'Email or password is incorrect.' }) })

    const error = await apiRequest('/accounts/login', { method: 'POST', body: {} }).catch((e) => e)

    expect(error.code).toBe('invalid_credentials')
    expect(error.message).toBe('Email or password is incorrect.')
    expect(calls.some((c) => c.key === 'POST /api/accounts/refresh')).toBe(false)
  })

  it('exposes Retry-After for rate-limited requests', async () => {
    mockApi({ ...CSRF, 'POST /api/accounts/login': () => json(429, { code: 'rate_limited' }, { 'Retry-After': '42' }) })

    const error = await apiRequest('/accounts/login', { method: 'POST', body: {} }).catch((e) => e)

    expect(error.retryAfterSeconds).toBe(42)
    expect(describeError(error)).toBe('Too many attempts. Try again in 42 seconds.')
  })

  it('exposes validation field errors', async () => {
    mockApi({ ...CSRF, 'POST /api/things': () => json(400, { errors: { email: ['Email is required.'] } }) })

    const error = await apiRequest('/things', { method: 'POST', body: {} }).catch((e) => e)

    expect(error.fieldErrors).toEqual({ email: ['Email is required.'] })
  })

  it('returns null for 204 No Content and describes network failures', async () => {
    mockApi({ ...CSRF, 'DELETE /api/things/1': () => new Response(null, { status: 204 }) })

    await expect(apiRequest('/things/1', { method: 'DELETE' })).resolves.toBeNull()
    expect(describeError(new TypeError('Failed to fetch'))).toMatch(/Cannot reach the server/)
  })
})
