// Product listing for /products, /search?q=, /category/:slug and /brand/:slug: filters, sort and pagination
// all live in the URL so results can be shared and the back button works.
import { useState } from 'react'
import { ApiError } from '../../api/httpClient.js'
import { hrefTo, navigate } from '../../navigation.js'
import { ProductCard } from '../home/ProductCard.jsx'
import { catalogApi } from './catalogApi.js'
import { pathOf, searchParamsFor, SORTS } from './listingParams.js'
import { Breadcrumb, ErrorState, LoadingState, NotFoundState } from './StatusViews.jsx'
import { useApiData } from './useApiData.js'

function AttributeFilter({ attribute, name, defaultValue }) {
  const id = `filter-${name}`
  const label = attribute.unit ? `${attribute.label} (${attribute.unit})` : attribute.label
  if (attribute.kind === 'choice' || attribute.kind === 'boolean') {
    const values = attribute.kind === 'boolean' ? ['true', 'false'] : attribute.allowedValues ?? []
    return (
      <div className="stack-sm">
        <label htmlFor={id} className="field-label">
          {label}
        </label>
        <select id={id} name={name} defaultValue={defaultValue ?? ''} className="field-input">
          <option value="">Any</option>
          {values.map((value) => (
            <option key={value} value={value}>
              {attribute.kind === 'boolean' ? (value === 'true' ? 'Yes' : 'No') : value}
            </option>
          ))}
        </select>
      </div>
    )
  }
  return (
    <div className="stack-sm">
      <label htmlFor={id} className="field-label">
        {label}
      </label>
      <input
        id={id}
        name={name}
        defaultValue={defaultValue ?? ''}
        className="field-input"
        inputMode={attribute.kind === 'text' ? undefined : 'decimal'}
      />
    </div>
  )
}

function FilterPanel({ scope, routeParams }) {
  const [type, setType] = useState(routeParams.type ?? '')
  const types = useApiData((signal) => catalogApi.getProductTypes(signal), 'product-types')
  const brands = useApiData((signal) => catalogApi.listBrands({ pageSize: 50 }, signal), 'brands-50')
  const selectedType = types.data?.find((t) => t.code === type)
  const attributes = selectedType
    ? [
        ...selectedType.specifications.filter((a) => a.filterable).map((a) => ({ attribute: a, name: `spec.${a.key}` })),
        ...selectedType.options.filter((a) => a.filterable).map((a) => ({ attribute: a, name: `opt.${a.key}` })),
      ]
    : []

  const onSubmit = (event) => {
    event.preventDefault()
    const form = new FormData(event.currentTarget)
    const next = { q: routeParams.q, sort: routeParams.sort }
    for (const [key, value] of form.entries()) {
      const text = value.toString().trim()
      if (text) next[key] = text
    }
    navigate(pathOf(scope), searchParamsFor({ kind: 'all' }, next))
  }

  return (
    <form aria-label="Filters" className="stack rounded-lg border border-border p-4" onSubmit={onSubmit}>
      <h2 className="text-lg">Filters</h2>
      <div className="stack-sm">
        <label htmlFor="filter-type" className="field-label">
          Product type
        </label>
        <select id="filter-type" name="type" value={type} onChange={(e) => setType(e.target.value)} className="field-input">
          <option value="">All types</option>
          {(types.data ?? []).map((t) => (
            <option key={t.code} value={t.code}>
              {t.displayName}
            </option>
          ))}
        </select>
      </div>
      {scope.kind !== 'brand' && (
        <div className="stack-sm">
          <label htmlFor="filter-brand" className="field-label">
            Brand
          </label>
          <select id="filter-brand" name="brand" defaultValue={routeParams.brand ?? ''} className="field-input">
            <option value="">All brands</option>
            {(brands.data?.items ?? []).map((b) => (
              <option key={b.slug} value={b.slug}>
                {b.name}
              </option>
            ))}
          </select>
        </div>
      )}
      <fieldset className="stack-sm">
        <legend className="field-label">Price (USD)</legend>
        <div className="flex gap-2">
          <label className="sr-only" htmlFor="filter-min">
            Minimum price
          </label>
          <input id="filter-min" name="minPrice" inputMode="decimal" placeholder="Min" defaultValue={routeParams.minPrice ?? ''} className="field-input" />
          <label className="sr-only" htmlFor="filter-max">
            Maximum price
          </label>
          <input id="filter-max" name="maxPrice" inputMode="decimal" placeholder="Max" defaultValue={routeParams.maxPrice ?? ''} className="field-input" />
        </div>
      </fieldset>
      {attributes.map(({ attribute, name }) => (
        <AttributeFilter key={name} attribute={attribute} name={name} defaultValue={routeParams[name]} />
      ))}
      <div className="cluster">
        <button type="submit" className="btn btn-primary btn-sm">
          Apply filters
        </button>
        <a href={hrefTo(pathOf(scope), { q: routeParams.q })} className="btn btn-ghost btn-sm">
          Clear
        </a>
      </div>
    </form>
  )
}

function titleOf(scope, routeParams, result) {
  if (scope.kind === 'search') return routeParams.q ? `Search results for “${routeParams.q}”` : 'Search'
  if (scope.kind === 'category') return result?.category?.name ?? 'Category'
  if (scope.kind === 'brand') return result?.brand?.name ?? 'Brand'
  return 'All products'
}

function Pagination({ scope, routeParams, page, pageSize, totalCount }) {
  const pages = Math.max(1, Math.ceil(totalCount / pageSize))
  if (pages <= 1) {
    return null
  }
  const link = (target) => hrefTo(pathOf(scope), { ...routeParams, page: target > 1 ? target : undefined })
  return (
    <nav aria-label="Pagination" className="flex items-center justify-between gap-3 pt-6">
      {page > 1 ? (
        <a href={link(page - 1)} className="btn btn-outline btn-sm">
          Previous page
        </a>
      ) : (
        <span />
      )}
      <p className="text-sm text-ink-muted">
        Page {page} of {pages}
      </p>
      {page < pages ? (
        <a href={link(page + 1)} className="btn btn-outline btn-sm">
          Next page
        </a>
      ) : (
        <span />
      )}
    </nav>
  )
}

/** `scope`: { kind: 'all' | 'search' | 'category' | 'brand', slug? }. */
export function ProductListPage({ scope, params: routeParams = {} }) {
  const apiParams = searchParamsFor(scope, routeParams)
  const requestKey = JSON.stringify(apiParams)
  const result = useApiData((signal) => catalogApi.searchProducts(apiParams, signal), requestKey)
  const data = result.data

  if (result.status === 'error' && result.error instanceof ApiError && result.error.status === 404) {
    return (
      <NotFoundState title={scope.kind === 'brand' ? 'Brand not found' : 'Category not found'}>
        <p className="text-ink-secondary">It may have been renamed or removed.</p>
      </NotFoundState>
    )
  }

  const title = titleOf(scope, routeParams, data)
  const sorts = SORTS.filter((s) => !s.needsQuery || routeParams.q)
  const via = scope.kind === 'category' ? scope.slug : undefined
  const breadcrumb =
    scope.kind === 'category' && data
      ? data.categoryPath.map((c) => ({ label: c.name, href: `#/category/${encodeURIComponent(c.slug)}` }))
      : null

  return (
    <section aria-labelledby="listing-title" className="section container-page stack">
      {breadcrumb && <Breadcrumb items={breadcrumb} />}
      <div className="flex flex-wrap items-end justify-between gap-3">
        <div className="stack-sm">
          <h1 id="listing-title">{title}</h1>
          {data && (
            <p className="text-sm text-ink-muted" aria-live="polite">
              {data.totalCount} {data.totalCount === 1 ? 'product' : 'products'}
            </p>
          )}
        </div>
        <div className="flex items-center gap-2">
          <label htmlFor="listing-sort" className="text-sm font-medium">
            Sort by
          </label>
          <select
            id="listing-sort"
            className="field-input w-auto"
            value={data?.sort ?? routeParams.sort ?? (routeParams.q ? 'relevance' : 'newest')}
            onChange={(e) => navigate(pathOf(scope), searchParamsFor({ kind: 'all' }, { ...routeParams, sort: e.target.value, page: undefined }))}
          >
            {sorts.map((s) => (
              <option key={s.value} value={s.value}>
                {s.label}
              </option>
            ))}
          </select>
        </div>
      </div>

      {data?.subcategories?.length > 0 && (
        <nav aria-label="Subcategories">
          <ul className="cluster">
            {data.subcategories.map((c) => (
              <li key={c.slug}>
                <a href={`#/category/${encodeURIComponent(c.slug)}`} className="btn btn-outline btn-sm">
                  {c.name}
                </a>
              </li>
            ))}
          </ul>
        </nav>
      )}

      <div className="grid gap-6 lg:grid-cols-[16rem_1fr]">
        <aside>
          <FilterPanel key={requestKey} scope={scope} routeParams={routeParams} />
        </aside>
        <div>
          {result.status === 'loading' && <LoadingState label="Loading products…" />}
          {result.status === 'error' && <ErrorState error={result.error} onRetry={result.reload} />}
          {result.status === 'ready' && data.items.length === 0 && (
            <div className="stack-sm rounded-lg border border-border p-6">
              <h2 className="text-lg">No products match</h2>
              <p className="text-ink-secondary">Try removing a filter or searching for something else.</p>
            </div>
          )}
          {result.status === 'ready' && data.items.length > 0 && (
            <>
              <ul className="grid-products" aria-label="Products">
                {data.items.map((product) => (
                  <li key={product.productId}>
                    <ProductCard product={product} via={via} headingLevel={2} />
                  </li>
                ))}
              </ul>
              <Pagination scope={scope} routeParams={routeParams} page={data.page} pageSize={data.pageSize} totalCount={data.totalCount} />
            </>
          )}
        </div>
      </div>
    </section>
  )
}
