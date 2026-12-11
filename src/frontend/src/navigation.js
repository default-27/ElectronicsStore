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
