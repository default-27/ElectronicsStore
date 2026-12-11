// Single boundary for HTTP calls to the backend. Feature API modules build on `apiRequest`;
// components never call fetch directly.
//
// Session transport (approved): HttpOnly cookies. The browser sends them automatically on
// same-origin requests; JavaScript never sees or stores a credential. Unsafe requests carry a
// CSRF token in the X-CSRF-TOKEN header. When the short-lived session expires (401), the client
// calls POST /api/accounts/refresh once and retries the original request.

const API_BASE_PATH = '/api'
const CSRF_PATH = '/accounts/csrf'
const REFRESH_PATH = '/accounts/refresh'
const SAFE_METHODS = new Set(['GET', 'HEAD', 'OPTIONS'])

// Endpoints where a 401 is a business answer (wrong password, invalid session), not an expired session.
const NO_REFRESH_PATHS = new Set(['/accounts/login', '/accounts/register', REFRESH_PATH])

/** Error raised for non-2xx responses; carries the RFC 9457 problem details when present. */
export class ApiError extends Error {
  constructor(status, problem, { retryAfterSeconds = null } = {}) {
    super(problem?.detail ?? problem?.title ?? `Request failed with status ${status}`)
    this.name = 'ApiError'
    this.status = status
    this.problem = problem ?? null
    this.code = problem?.code ?? null
    this.retryAfterSeconds = retryAfterSeconds
  }

  /** Field errors from a validation problem: `{ fieldName: ['message'] }`. */
  get fieldErrors() {
    return this.problem?.errors ?? {}
  }
}

let csrfToken = null
let refreshInFlight = null
const sessionExpiredListeners = new Set()

/** Forget the CSRF token; it is tied to the signed-in user, so call this when the user changes. */
export function clearCsrfToken() {
  csrfToken = null
}

/** Subscribe to "the session ended and could not be refreshed". Returns an unsubscribe function. */
export function onSessionExpired(listener) {
  sessionExpiredListeners.add(listener)
  return () => sessionExpiredListeners.delete(listener)
}

async function send(path, { method, body, signal, headers, csrf }) {
  return fetch(`${API_BASE_PATH}${path}`, {
    method,
    signal,
    credentials: 'same-origin',
    headers: {
      Accept: 'application/json',
      ...(body !== undefined && { 'Content-Type': 'application/json' }),
      ...(csrf && { 'X-CSRF-TOKEN': csrf }),
      ...headers,
    },
    body: body !== undefined ? JSON.stringify(body) : undefined,
  })
}

async function readPayload(response) {
  const isJson = /json/i.test(response.headers.get('Content-Type') ?? '')
  return response.status === 204 || !isJson ? null : response.json()
}

function toError(response, payload) {
  const retryAfter = Number.parseInt(response.headers.get('Retry-After') ?? '', 10)
  return new ApiError(response.status, payload, {
    retryAfterSeconds: Number.isFinite(retryAfter) ? retryAfter : null,
  })
}

async function getCsrfToken(signal) {
  if (!csrfToken) {
    const response = await send(CSRF_PATH, { method: 'GET', signal })
    const payload = await readPayload(response)
    if (!response.ok) {
      throw toError(response, payload)
    }
    csrfToken = payload.token
  }
  return csrfToken
}

/** One refresh at a time: concurrent 401s share the same refresh call. */
function refreshSession() {
  refreshInFlight ??= send(REFRESH_PATH, { method: 'POST' })
    .then((response) => response.ok)
    .catch(() => false)
    .finally(() => {
      refreshInFlight = null
    })
  return refreshInFlight
}

export async function apiRequest(path, { method = 'GET', body, signal, headers } = {}) {
  const upperMethod = method.toUpperCase()
  const needsCsrf = !SAFE_METHODS.has(upperMethod) && path !== REFRESH_PATH

  const attempt = async () =>
    send(path, {
      method: upperMethod,
      body,
      signal,
      headers,
      csrf: needsCsrf ? await getCsrfToken(signal) : undefined,
    })

  let response = await attempt()
  let payload = await readPayload(response)

  // The CSRF token belongs to the previous user (sign-in/out happened elsewhere): fetch a new one once.
  if (response.status === 400 && payload?.code === 'csrf_invalid') {
    clearCsrfToken()
    response = await attempt()
    payload = await readPayload(response)
  }

  if (response.status === 401 && !NO_REFRESH_PATHS.has(path)) {
    if (await refreshSession()) {
      // A token fetched while the session was expired was issued to an anonymous caller.
      clearCsrfToken()
      response = await attempt()
      payload = await readPayload(response)
    } else {
      clearCsrfToken()
      sessionExpiredListeners.forEach((listener) => listener())
    }
  }

  if (!response.ok) {
    throw toError(response, payload)
  }

  return payload
}

/** User-facing message for any error thrown by `apiRequest` (or a network failure). */
export function describeError(error) {
  if (error instanceof ApiError) {
    if (error.status === 429) {
      return error.retryAfterSeconds
        ? `Too many attempts. Try again in ${error.retryAfterSeconds} seconds.`
        : 'Too many attempts. Try again later.'
    }
    if (error.status >= 500) {
      return 'Something went wrong on our side. Try again.'
    }
    return error.message
  }
  if (error?.name === 'AbortError') {
    return 'The request was cancelled.'
  }
  return 'Cannot reach the server. Check your connection and try again.'
}
