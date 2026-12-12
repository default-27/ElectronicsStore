// Products tab: searchable list across all statuses, and the create form.
import { useSubmit } from '../../../components/formState.js'
import { hrefTo, navigate } from '../../../navigation.js'
import { catalogAdminApi } from '../catalogApi.js'
import { ErrorState, LoadingState } from '../StatusViews.jsx'
import { useApiData } from '../useApiData.js'
import { Notice } from './adminForms.jsx'
import { ProductForm } from './ProductForm.jsx'
import { useProductFormData } from './useProductFormData.js'

const STATUSES = ['DRAFT', 'PUBLISHED', 'ARCHIVED']

export function ProductList({ params }) {
  const query = { q: params.q, status: params.status, page: params.page, pageSize: 25 }
  const result = useApiData((signal) => catalogAdminApi.listProducts(query, signal), JSON.stringify(query))

  const onSearch = (event) => {
    event.preventDefault()
    const data = new FormData(event.currentTarget)
    const q = data.get('q')?.toString().trim()
    const status = data.get('status')?.toString()
    navigate('/admin/catalog', Object.fromEntries(Object.entries({ q, status }).filter(([, v]) => v)))
  }

  const data = result.data
  const pages = data ? Math.max(1, Math.ceil(data.totalCount / data.pageSize)) : 1

  return (
    <div className="stack">
      <div className="flex flex-wrap items-end justify-between gap-3">
        <form role="search" aria-label="Search products" className="flex flex-wrap items-end gap-2" onSubmit={onSearch}>
          <div className="stack-sm">
            <label htmlFor="admin-q" className="field-label">
              Name, slug or SKU
            </label>
            <input id="admin-q" name="q" type="search" defaultValue={params.q ?? ''} className="field-input" />
          </div>
          <div className="stack-sm">
            <label htmlFor="admin-status" className="field-label">
              Status
            </label>
            <select id="admin-status" name="status" defaultValue={params.status ?? ''} className="field-input">
              <option value="">Any status</option>
              {STATUSES.map((s) => (
                <option key={s} value={s}>
                  {s.toLowerCase()}
                </option>
              ))}
            </select>
          </div>
          <button type="submit" className="btn btn-outline">
            Search
          </button>
        </form>
        <a href="#/admin/catalog?product=new" className="btn btn-primary">
          New product
        </a>
      </div>

      {result.status === 'loading' && <LoadingState label="Loading products…" />}
      {result.status === 'error' && <ErrorState error={result.error} onRetry={result.reload} />}
      {result.status === 'ready' && data.items.length === 0 && <p className="text-ink-muted">No products found.</p>}
      {result.status === 'ready' && data.items.length > 0 && (
        <div className="overflow-x-auto">
          <table className="w-full text-left text-sm">
            <caption className="sr-only">Products</caption>
            <thead>
              <tr className="border-b border-border">
                <th scope="col" className="py-2 pr-3">Name</th>
                <th scope="col" className="py-2 pr-3">Type</th>
                <th scope="col" className="py-2 pr-3">Brand</th>
                <th scope="col" className="py-2 pr-3">Status</th>
                <th scope="col" className="py-2 pr-3">Active variants</th>
              </tr>
            </thead>
            <tbody>
              {data.items.map((p) => (
                <tr key={p.productId} className="border-b border-border">
                  <td className="py-2 pr-3">
                    <a href={hrefTo('/admin/catalog', { product: p.productId })} className="link">
                      {p.name}
                    </a>
                  </td>
                  <td className="py-2 pr-3">{p.productTypeCode}</td>
                  <td className="py-2 pr-3">{p.brandName ?? '—'}</td>
                  <td className="py-2 pr-3">
                    <span className="badge">{p.status}</span>
                  </td>
                  <td className="py-2 pr-3">
                    {p.activeVariantCount} / {p.variantCount}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {pages > 1 && (
        <nav aria-label="Pagination" className="cluster">
          {data.page > 1 && (
            <a className="btn btn-outline btn-sm" href={hrefTo('/admin/catalog', { ...params, page: data.page - 1 })}>
              Previous page
            </a>
          )}
          <span className="text-sm text-ink-muted">
            Page {data.page} of {pages}
          </span>
          {data.page < pages && (
            <a className="btn btn-outline btn-sm" href={hrefTo('/admin/catalog', { ...params, page: data.page + 1 })}>
              Next page
            </a>
          )}
        </nav>
      )}
    </div>
  )
}

export function NewProduct() {
  const formData = useProductFormData()
  const { submit, pending, message, fieldErrors } = useSubmit(async (body) => {
    const created = await catalogAdminApi.createProduct(body)
    navigate('/admin/catalog', { product: created.productId })
  })

  return (
    <section aria-labelledby="new-product-title" className="stack">
      <a href="#/admin/catalog" className="link w-fit text-sm">
        Back to products
      </a>
      <h2 id="new-product-title">New product</h2>
      <p className="text-sm text-ink-muted">New products start as drafts. Add an active variant before publishing.</p>
      <Notice error={message} />
      {formData.status === 'loading' && <LoadingState />}
      {formData.status === 'error' && <ErrorState error={formData.error} onRetry={formData.reload} />}
      {formData.status === 'ready' && (
        <ProductForm
          types={formData.types}
          brands={formData.brands}
          categories={formData.categories}
          onSubmit={submit}
          pending={pending}
          fieldErrors={fieldErrors}
          submitLabel="Create draft"
        />
      )}
    </section>
  )
}
