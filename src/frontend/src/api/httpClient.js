// Single boundary for HTTP calls to the backend. Feature API modules build on `apiRequest`;
// components never call fetch directly. Credential handling is added in Phase 01 once the
// session transport (cookie vs bearer) is approved.

const API_BASE_PATH = '/api'

/** Error raised for non-2xx responses; carries the RFC 9457 problem details when present. */
export class ApiError extends Error {
  constructor(status, problem) {
    super(problem?.title ?? `Request failed with status ${status}`)
    this.name = 'ApiError'
    this.status = status
    this.problem = problem ?? null
  }
}

export async function apiRequest(path, { method = 'GET', body, signal, headers } = {}) {
  const response = await fetch(`${API_BASE_PATH}${path}`, {
    method,
    signal,
    headers: {
      Accept: 'application/json',
      ...(body !== undefined && { 'Content-Type': 'application/json' }),
      ...headers,
    },
    body: body !== undefined ? JSON.stringify(body) : undefined,
  })

  const isJson = /json/i.test(response.headers.get('Content-Type') ?? '')
  const payload = response.status === 204 || !isJson ? null : await response.json()

  if (!response.ok) {
    throw new ApiError(response.status, payload)
  }

  return payload
}
