// Small accessible form building blocks shared by account pages.
import { useId } from 'react'

export function Field({ label, name, error, hint, type = 'text', ...inputProps }) {
  const id = useId()
  const errorId = `${id}-error`
  const hintId = `${id}-hint`
  const describedBy = [hint && hintId, error && errorId].filter(Boolean).join(' ') || undefined

  return (
    <div className="field">
      <label htmlFor={id}>{label}</label>
      <input id={id} name={name} type={type} aria-invalid={error ? true : undefined} aria-describedby={describedBy} {...inputProps} />
      {hint && (
        <small id={hintId} className="field-hint">
          {hint}
        </small>
      )}
      {error && (
        <small id={errorId} className="field-error">
          {error}
        </small>
      )}
    </div>
  )
}

export function FormMessage({ error, success }) {
  if (error) {
    return (
      <p role="alert" className="message message-error">
        {error}
      </p>
    )
  }
  if (success) {
    return (
      <p role="status" className="message message-success">
        {success}
      </p>
    )
  }
  return null
}

export function SubmitButton({ pending, children, pendingText = 'Please wait…', ...props }) {
  return (
    <button type="submit" disabled={pending} aria-busy={pending || undefined} {...props}>
      {pending ? pendingText : children}
    </button>
  )
}
