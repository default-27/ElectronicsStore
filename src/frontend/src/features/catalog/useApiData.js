// Loads data from a GET request: aborts on change/unmount, and exposes loading/error states and reload.
import { useCallback, useEffect, useRef, useState } from 'react'

/**
 * `load(signal)` returns a promise; `key` identifies the request (re-run when it changes, not when a new
 * `load` closure is passed). Returns { status: 'loading' | 'ready' | 'error', data, error, reload }.
 */
export function useApiData(load, key) {
  const [state, setState] = useState({ key: null, status: 'loading', data: null, error: null })
  const [version, setVersion] = useState(0)
  const loadRef = useRef(load)

  useEffect(() => {
    loadRef.current = load
  })

  useEffect(() => {
    const controller = new AbortController()
    loadRef.current(controller.signal)
      .then((data) => setState({ key, status: 'ready', data, error: null }))
      .catch((error) => {
        if (!controller.signal.aborted) {
          setState({ key, status: 'error', data: null, error })
        }
      })
    return () => controller.abort()
  }, [key, version])

  const reload = useCallback(() => setVersion((v) => v + 1), [])
  // A new key shows loading until its own response arrives (never the previous key's data).
  const current = state.key === key ? state : { status: 'loading', data: null, error: null }
  return { ...current, reload }
}
