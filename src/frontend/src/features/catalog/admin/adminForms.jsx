// Form controls for the catalog admin screens (design-system classes, accessible labels and errors).
import { useId } from 'react'

export function AdminField({ label, name, error, hint, as = 'input', children, ...props }) {
  const id = useId()
  const describedBy = [hint && `${id}-hint`, error && `${id}-error`].filter(Boolean).join(' ') || undefined
  const Control = as
  return (
    <div className="stack-sm">
      <label htmlFor={id} className="field-label">
        {label}
      </label>
      <Control id={id} name={name} className="field-input" aria-invalid={error ? true : undefined} aria-describedby={describedBy} {...props}>
        {children}
      </Control>
      {hint && (
        <small id={`${id}-hint`} className="field-help">
          {hint}
        </small>
      )}
      {error && (
        <small id={`${id}-error`} className="field-error">
          {error}
        </small>
      )}
    </div>
  )
}

export function Notice({ error, success }) {
  if (error) {
    return (
      <p role="alert" className="alert alert-error">
        {error}
      </p>
    )
  }
  if (success) {
    return (
      <p role="status" className="alert alert-success">
        {success}
      </p>
    )
  }
  return null
}
