// /categories and /brands index pages.
import { useState } from 'react'
import { catalogApi } from './catalogApi.js'
import { useCatalogNav } from './catalogNavState.js'
import { ErrorState, LoadingState } from './StatusViews.jsx'
import { useApiData } from './useApiData.js'

function CategoryList({ nodes }) {
  return (
    <ul className="stack-sm">
      {nodes.map((node) => (
        <li key={node.categoryId}>
          <a href={`#/category/${encodeURIComponent(node.slug)}`} className="link font-semibold">
            {node.name}
          </a>{' '}
          <span className="text-sm text-ink-muted">({node.productCount})</span>
          {node.children.length > 0 && (
            <div className="mt-2 border-l border-border pl-4">
              <CategoryList nodes={node.children} />
            </div>
          )}
        </li>
      ))}
    </ul>
  )
}

export function CategoriesPage() {
  const { status, categories, error, reload } = useCatalogNav()
  return (
    <section aria-labelledby="categories-page-title" className="section container-page stack">
      <h1 id="categories-page-title">All categories</h1>
      {status === 'loading' && <LoadingState />}
      {status === 'error' && <ErrorState error={error} onRetry={reload} />}
      {status === 'ready' && (categories.length ? <CategoryList nodes={categories} /> : <p>No categories yet.</p>)}
    </section>
  )
}

export function BrandsPage() {
  const [page, setPage] = useState(1)
  const result = useApiData((signal) => catalogApi.listBrands({ page, pageSize: 50 }, signal), `brands-page-${page}`)
  const data = result.data
  const pages = data ? Math.max(1, Math.ceil(data.totalCount / data.pageSize)) : 1

  return (
    <section aria-labelledby="brands-page-title" className="section container-page stack">
      <h1 id="brands-page-title">All brands</h1>
      {result.status === 'loading' && <LoadingState />}
      {result.status === 'error' && <ErrorState error={result.error} onRetry={result.reload} />}
      {result.status === 'ready' && (
        <>
          <ul className="grid grid-cols-2 gap-3 sm:grid-cols-4 lg:grid-cols-6">
            {data.items.map((brand) => (
              <li key={brand.slug}>
                <a
                  href={`#/brand/${encodeURIComponent(brand.slug)}`}
                  className="flex h-16 items-center justify-center rounded-md border border-border px-3 text-center text-sm font-bold text-ink-secondary no-underline hover:border-brand-600 hover:text-brand-700"
                >
                  {brand.name}
                </a>
              </li>
            ))}
          </ul>
          {pages > 1 && (
            <div className="cluster">
              <button type="button" className="btn btn-outline btn-sm" disabled={page <= 1} onClick={() => setPage(page - 1)}>
                Previous page
              </button>
              <button type="button" className="btn btn-outline btn-sm" disabled={page >= pages} onClick={() => setPage(page + 1)}>
                Next page
              </button>
            </div>
          )}
        </>
      )}
    </section>
  )
}
