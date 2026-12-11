import { vi } from 'vitest'

export function json(status, body, headers = {}) {
  return new Response(body === undefined ? null : JSON.stringify(body), {
    status,
    headers: { 'Content-Type': status >= 400 ? 'application/problem+json' : 'application/json', ...headers },
  })
}

/**
 * Mocks fetch with a route table: keys are "METHOD /api/path"; values are a Response factory or an
 * array of factories consumed in order (the last one repeats). Returns the recorded calls.
 */
export function mockApi(routes) {
  const calls = []
  const queues = Object.fromEntries(Object.entries(routes).map(([key, value]) => [key, Array.isArray(value) ? [...value] : [value]]))

  vi.spyOn(globalThis, 'fetch').mockImplementation(async (url, init = {}) => {
    const key = `${init.method ?? 'GET'} ${url}`
    calls.push({ key, url, init })
    const queue = queues[key]
    if (!queue) {
      return json(404, { title: `Unmocked ${key}` })
    }
    const factory = queue.length > 1 ? queue.shift() : queue[0]
    return typeof factory === 'function' ? factory(init) : factory
  })

  return calls
}

export const CSRF = { 'GET /api/accounts/csrf': () => json(200, { token: 'csrf-1' }) }
export const SIGNED_OUT = {
  ...CSRF,
  'GET /api/accounts/profile': () => json(401, { title: 'Unauthorized' }),
  'POST /api/accounts/refresh': () => json(401, { code: 'session_invalid' }),
}
export const PROFILE = {
  userId: 'u1',
  email: 'jane@example.com',
  firstName: 'Jane',
  lastName: 'Doe',
  phone: null,
  roles: ['CUSTOMER'],
}
