// Placeholder for storefront routes whose features arrive in later phases (catalog, cart, orders…).
export function ComingSoonPage({ path, params }) {
  const query = path === '/search' ? params?.q : null
  return (
    <section aria-labelledby="coming-soon-title" className="section container-page">
      <div className="container-prose stack items-start rounded-lg border border-border p-6 md:p-10">
        <p className="badge badge-info">Coming soon</p>
        <h1 id="coming-soon-title">{query ? `Search results for “${query}”` : 'This page is on its way'}</h1>
        <p className="text-ink-secondary">
          This part of the store is still being built. In the meantime, explore the home page or manage your account.
        </p>
        <div className="cluster">
          <a href="#/" className="btn btn-primary">
            Back to home
          </a>
          <a href="#/account" className="btn btn-outline">
            Your account
          </a>
        </div>
      </div>
    </section>
  )
}
