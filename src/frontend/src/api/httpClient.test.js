import { afterEach, describe, expect, it, vi } from 'vitest'
import { ApiError, apiRequest } from './httpClient.js'

function mockFetch(status, body, contentType = 'application/json') {
  const response = new Response(body === undefined ? null : JSON.stringify(body), {
    status,
    headers: { 'Content-Type': contentType },
  })
  return vi.spyOn(globalThis, 'fetch').mockResolvedValue(response)
}

describe('apiRequest', () => {
  afterEach(() => vi.restoreAllMocks())

  it('prefixes the API base path and returns parsed JSON', async () => {
    const fetchSpy = mockFetch(200, { ok: true })

    await expect(apiRequest('/things')).resolves.toEqual({ ok: true })
    expect(fetchSpy).toHaveBeenCalledWith('/api/things', expect.objectContaining({ method: 'GET' }))
  })

  it('serializes a JSON body', async () => {
    const fetchSpy = mockFetch(201, { id: 1 })

    await apiRequest('/things', { method: 'POST', body: { name: 'x' } })

    const [, init] = fetchSpy.mock.calls[0]
    expect(init.body).toBe('{"name":"x"}')
    expect(init.headers['Content-Type']).toBe('application/json')
  })

  it('throws ApiError carrying problem details on failure', async () => {
    mockFetch(409, { title: 'Conflict', status: 409 }, 'application/problem+json')

    const error = await apiRequest('/things').catch((e) => e)

    expect(error).toBeInstanceOf(ApiError)
    expect(error.status).toBe(409)
    expect(error.problem.title).toBe('Conflict')
  })

  it('returns null for 204 No Content', async () => {
    vi.spyOn(globalThis, 'fetch').mockResolvedValue(new Response(null, { status: 204 }))

    await expect(apiRequest('/things/1', { method: 'DELETE' })).resolves.toBeNull()
  })
})
