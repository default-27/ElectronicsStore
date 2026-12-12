// Shared loading / error / empty states for catalog pages.
import { describeError } from '../../api/httpClient.js'

export function LoadingState({ label = 'Loading…' }) {
  return (
    <p role="status" className="py-10 text-center text-ink-muted">
      {label}
    </p>
  )
}

export function ErrorState({ error, onRetry }) {
  return (
    <div role="alert" className="alert alert-error stack-sm items-start">
      <p>{describeError(error)}</p>
      {onRetry && (
        <button type="button" className="btn btn-outline btn-sm" onClick={onRetry}>
          Try again
        </button>
      )}
    </div>
  )
}

export function NotFoundState({ title, children }) {
  return (
    <section aria-labelledby="not-found-title" className="section container-page">
      <div className="container-prose stack items-start rounded-lg border border-border p-6 md:p-10">
        <h1 id="not-found-title">{title}</h1>
        {children}
        <a href="#/products" className="btn btn-primary">
          Browse all products
        </a>
      </div>
    </section>
  )
}

export function Breadcrumb({ items }) {
  if (!items?.length) {
    return null
  }
  return (
    <nav aria-label="Breadcrumb" className="text-sm text-ink-muted">
      <ol className="flex flex-wrap items-center gap-1">
        <li>
          <a href="#/" className="link-muted">
            Home
          </a>
        </li>
        {items.map((item, index) => (
          <li key={item.href ?? item.label} className="flex items-center gap-1">
            <span aria-hidden="true">/</span>
            {index === items.length - 1 ? (
              <span aria-current="page" className="text-ink">
                {item.label}
              </span>
            ) : (
              <a href={item.href} className="link-muted">
                {item.label}
              </a>
            )}
          </li>
        ))}
      </ol>
    </nav>
  )
}
