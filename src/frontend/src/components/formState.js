// Form state helpers shared by account pages (kept apart from components for fast refresh).
import { useCallback, useRef, useState } from 'react'
import { ApiError, describeError } from '../api/httpClient.js'

/** Maps server field names (camelCase) to the error messages to show next to inputs. */
function fieldErrorsOf(error) {
  if (!(error instanceof ApiError)) {
    return {}
  }
  return Object.fromEntries(Object.entries(error.fieldErrors).map(([field, messages]) => [field, messages.join(' ')]))
}

/**
 * Wraps an async submit: ignores duplicate submits while one is pending, and exposes
 * a form-level message plus per-field errors from Problem Details.
 */
export function useSubmit(action) {
  const [pending, setPending] = useState(false)
  const [error, setError] = useState(null)
  const inFlight = useRef(false)

  const submit = useCallback(
    async (...args) => {
      if (inFlight.current) {
        return undefined
      }
      inFlight.current = true
      setPending(true)
      setError(null)
      try {
        return await action(...args)
      } catch (caught) {
        setError(caught)
        return undefined
      } finally {
        inFlight.current = false
        setPending(false)
      }
    },
    [action],
  )

  const fieldErrors = fieldErrorsOf(error)
  const hasFieldErrors = Object.keys(fieldErrors).length > 0
  return {
    submit,
    pending,
    error,
    // Field errors are shown inline; the banner only repeats them as a summary.
    message: error ? (hasFieldErrors ? 'Please correct the highlighted fields.' : describeError(error)) : null,
    fieldErrors,
    reset: () => setError(null),
  }
}

/** Reads a FormData into a plain object of trimmed strings (passwords untouched). */
export function formValues(form) {
  const values = {}
  for (const [key, value] of new FormData(form).entries()) {
    values[key] = typeof value === 'string' && !/password/i.test(key) ? value.trim() : value
  }
  return values
}
