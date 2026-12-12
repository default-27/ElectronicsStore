// Minimal hash-based navigation (no router library is selected). Routes look like
// "#/login" or "#/reset-password?email=...&token=..."; the fragment is never sent to the server.
import { useEffect, useState } from 'react'

export function parseHash(hash) {
  const value = (hash ?? '').replace(/^#/, '') || '/'
  const [path, query = ''] = value.split('?')
  return { path: path || '/', params: Object.fromEntries(new URLSearchParams(query)) }
}

export function navigate(path, params) {
  const query = params ? `?${new URLSearchParams(params)}` : ''
  window.location.hash = `${path}${query}`
}

export function useHashRoute() {
  const [route, setRoute] = useState(() => parseHash(window.location.hash))

  useEffect(() => {
    const onChange = () => setRoute(parseHash(window.location.hash))
    window.addEventListener('hashchange', onChange)
    return () => window.removeEventListener('hashchange', onChange)
  }, [])

  return route
}

/**
 * Matches a path against a pattern with `:name` segments ("/product/:slug").
 * Returns the decoded params, or null when the path does not match.
 */
export function matchRoute(path, pattern) {
  const pathParts = path.split('/').filter(Boolean)
  const patternParts = pattern.split('/').filter(Boolean)
  if (pathParts.length !== patternParts.length) {
    return null
  }
  const params = {}
  for (let i = 0; i < patternParts.length; i += 1) {
    const expected = patternParts[i]
    if (expected.startsWith(':')) {
      try {
        params[expected.slice(1)] = decodeURIComponent(pathParts[i])
      } catch {
        return null
      }
    } else if (expected !== pathParts[i]) {
      return null
    }
  }
  return params
}

/** Builds a "#/path?query" href, dropping empty query values. */
export function hrefTo(path, params) {
  const entries = Object.entries(params ?? {}).filter(([, value]) => value !== undefined && value !== null && value !== '')
  return `#${path}${entries.length ? `?${new URLSearchParams(entries)}` : ''}`
}
