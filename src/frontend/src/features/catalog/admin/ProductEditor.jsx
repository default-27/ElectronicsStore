// Product editor: details, publish/archive, variants and media. Every change reloads the server's view.
import { useState } from 'react'
import { formValues, useSubmit } from '../../../components/formState.js'
import { formatUsd } from '../../../lib/format.js'
import { catalogAdminApi } from '../catalogApi.js'
import { sizedImageUrl } from '../productImage.js'
import { ErrorState, LoadingState } from '../StatusViews.jsx'
import { useApiData } from '../useApiData.js'
import { AttributeFields } from './AttributeFields.jsx'
import { AdminField, Notice } from './adminForms.jsx'
import { blankToUndefined, readAttributes } from './adminValues.js'
import { ProductForm } from './ProductForm.jsx'
import { useProductFormData } from './useProductFormData.js'

function describeOptions(values) {
  const entries = Object.entries(values ?? {})
  return entries.length ? entries.map(([k, v]) => `${k}: ${v}`).join(', ') : 'Default'
}

/** Runs an admin action with duplicate-submit protection, then reloads; `confirmText` asks first. */
function useAction(reload) {
  const [success, setSuccess] = useState(null)
  const action = useSubmit(async (run, done, confirmText) => {
    if (confirmText && !window.confirm(confirmText)) {
      return
    }
    setSuccess(null)
    await run()
    setSuccess(done)
    reload()
  })
  return { ...action, success }
}

function StatusPanel({ product, reload }) {
  const { submit, pending, message, success } = useAction(reload)
  const hasActiveVariant = product.variants.some((v) => v.status === 'ACTIVE')

  return (
    <section aria-labelledby="status-title" className="stack-sm rounded-lg border border-border p-4">
      <h3 id="status-title">Status: {product.status}</h3>
      <Notice error={message} success={success} />
      {!hasActiveVariant && product.status !== 'PUBLISHED' && (
        <p className="text-sm text-ink-muted">Activate at least one variant before publishing.</p>
      )}
      <div className="cluster">
        {product.status !== 'PUBLISHED' && (
          <button
            type="button"
            className="btn btn-primary btn-sm"
            disabled={pending}
            onClick={() => submit(() => catalogAdminApi.publishProduct(product.productId), 'Product published.', 'Publish this product to the storefront?')}
          >
            Publish
          </button>
        )}
        {product.status !== 'ARCHIVED' && (
          <button
            type="button"
            className="btn btn-outline btn-sm"
            disabled={pending}
            onClick={() =>
              submit(() => catalogAdminApi.archiveProduct(product.productId), 'Product archived.', 'Archive this product? Customers will no longer see it.')
            }
          >
            Archive
          </button>
        )}
      </div>
    </section>
  )
}

function VariantsPanel({ product, type, reload }) {
  const rowAction = useAction(reload)
  const [formKey, setFormKey] = useState(0)
  const create = useSubmit(async (form) => {
    const values = formValues(form)
    await catalogAdminApi.createVariant(product.productId, {
      sku: values.sku,
      displayName: blankToUndefined(values.displayName),
      price: values.price === '' ? undefined : Number(values.price),
      maxPerCheckoutQuantity: values.maxPerCheckoutQuantity === '' ? undefined : Number(values.maxPerCheckoutQuantity),
      optionValues: type ? readAttributes(form, type.options, 'opt.') : {},
    })
    setFormKey((k) => k + 1)
    reload()
  })

  return (
    <section aria-labelledby="variants-title" className="stack rounded-lg border border-border p-4">
      <h3 id="variants-title">Variants</h3>
      <Notice error={rowAction.message} success={rowAction.success} />
      {product.variants.length === 0 ? (
        <p className="text-sm text-ink-muted">No variants yet.</p>
      ) : (
        <div className="overflow-x-auto">
          <table className="w-full text-left text-sm">
            <caption className="sr-only">Variants</caption>
            <thead>
              <tr className="border-b border-border">
                <th scope="col" className="py-2 pr-3">SKU</th>
                <th scope="col" className="py-2 pr-3">Name</th>
                <th scope="col" className="py-2 pr-3">Options</th>
                <th scope="col" className="py-2 pr-3">Price</th>
                <th scope="col" className="py-2 pr-3">Status</th>
                <th scope="col" className="py-2 pr-3">Actions</th>
              </tr>
            </thead>
            <tbody>
              {product.variants.map((v) => (
                <tr key={v.variantId} className="border-b border-border">
                  <td className="py-2 pr-3 font-mono">{v.sku}</td>
                  <td className="py-2 pr-3">{v.displayName}</td>
                  <td className="py-2 pr-3">{describeOptions(v.optionValues)}</td>
                  <td className="py-2 pr-3">{formatUsd(v.price)}</td>
                  <td className="py-2 pr-3">{v.status}</td>
                  <td className="py-2 pr-3">
                    {v.status !== 'ACTIVE' ? (
                      <button
                        type="button"
                        className="btn btn-outline btn-sm"
                        disabled={rowAction.pending}
                        onClick={() => rowAction.submit(() => catalogAdminApi.activateVariant(product.productId, v.variantId), `${v.sku} activated.`)}
                      >
                        Activate <span className="sr-only">{v.sku}</span>
                      </button>
                    ) : (
                      <button
                        type="button"
                        className="btn btn-outline btn-sm"
                        disabled={rowAction.pending}
                        onClick={() =>
                          rowAction.submit(
                            () => catalogAdminApi.archiveVariant(product.productId, v.variantId),
                            `${v.sku} archived.`,
                            `Archive ${v.sku}? It can no longer be bought.`,
                          )
                        }
                      >
                        Archive <span className="sr-only">{v.sku}</span>
                      </button>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      <form
        key={formKey}
        aria-label="Add variant"
        className="stack border-t border-border pt-4"
        noValidate
        onSubmit={(event) => {
          event.preventDefault()
          create.submit(event.currentTarget)
        }}
      >
        <h4>Add a variant</h4>
        <Notice error={create.message} />
        <div className="grid gap-4 md:grid-cols-2">
          <AdminField label="SKU *" name="sku" error={create.fieldErrors.sku} required />
          <AdminField label="Display name" name="displayName" hint="Defaults to “Standard”." error={create.fieldErrors.displayName} />
          <AdminField label="Price (USD) *" name="price" inputMode="decimal" error={create.fieldErrors.price} required />
          <AdminField
            label="Max per checkout"
            name="maxPerCheckoutQuantity"
            inputMode="numeric"
            hint="Defaults to 5."
            error={create.fieldErrors.maxPerCheckoutQuantity}
          />
        </div>
        {type?.options.length > 0 && <AttributeFields attributes={type.options} prefix="opt." error={create.fieldErrors.optionValues} />}
        <button type="submit" className="btn btn-primary btn-sm w-fit" disabled={create.pending} aria-busy={create.pending || undefined}>
          {create.pending ? 'Adding…' : 'Add variant'}
        </button>
      </form>
    </section>
  )
}

function MediaPanel({ product, reload }) {
  const rowAction = useAction(reload)
  const [formKey, setFormKey] = useState(0)
  const add = useSubmit(async (form) => {
    const values = formValues(form)
    try {
      await catalogAdminApi.addMedia(product.productId, {
        sourceReference: values.sourceReference,
        variantId: blankToUndefined(values.variantId),
        altText: blankToUndefined(values.altText),
        isPrimary: values.isPrimary === 'on',
      })
      setFormKey((k) => k + 1)
    } finally {
      reload() // a failed upload can leave a pending row that can be retried
    }
  })
  const media = product.media.filter((m) => m.status !== 'DELETED')

  return (
    <section aria-labelledby="media-title" className="stack rounded-lg border border-border p-4">
      <h3 id="media-title">Images</h3>
      <Notice error={rowAction.message} success={rowAction.success} />
      {media.length === 0 ? (
        <p className="text-sm text-ink-muted">No images yet.</p>
      ) : (
        <ul className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
          {media.map((m) => {
            const variant = product.variants.find((v) => v.variantId === m.variantId)
            return (
              <li key={m.mediaId} className="stack-sm rounded-md border border-border p-2">
                <img src={sizedImageUrl(m.url, { w: 240, h: 180 })} alt={m.altText ?? ''} width="240" height="180" className="w-full rounded-sm object-cover" />
                <p className="text-xs text-ink-muted">
                  {m.status}
                  {m.isPrimary && ' · Primary'}
                  {variant ? ` · ${variant.sku}` : ' · Shared'}
                </p>
                <div className="cluster">
                  {m.status === 'ACTIVE' && !m.isPrimary && (
                    <button
                      type="button"
                      className="btn btn-outline btn-sm"
                      disabled={rowAction.pending}
                      onClick={() => rowAction.submit(() => catalogAdminApi.setPrimaryMedia(product.productId, m.mediaId), 'Primary image updated.')}
                    >
                      Make primary
                    </button>
                  )}
                  {(m.status === 'PENDING_UPLOAD' || m.status === 'DELETION_PENDING') && (
                    <button
                      type="button"
                      className="btn btn-outline btn-sm"
                      disabled={rowAction.pending}
                      onClick={() => rowAction.submit(() => catalogAdminApi.retryMedia(product.productId, m.mediaId), 'Image updated.')}
                    >
                      Retry
                    </button>
                  )}
                  {m.status !== 'DELETION_PENDING' && (
                    <button
                      type="button"
                      className="btn btn-ghost btn-sm"
                      disabled={rowAction.pending}
                      onClick={() =>
                        rowAction.submit(() => catalogAdminApi.deleteMedia(product.productId, m.mediaId), 'Image deleted.', 'Delete this image?')
                      }
                    >
                      Delete
                    </button>
                  )}
                </div>
              </li>
            )
          })}
        </ul>
      )}

      <form
        key={formKey}
        aria-label="Add image"
        className="stack border-t border-border pt-4"
        noValidate
        onSubmit={(event) => {
          event.preventDefault()
          add.submit(event.currentTarget)
        }}
      >
        <h4>Add an image</h4>
        <Notice error={add.message} />
        <AdminField
          label="Unsplash photo ID or URL *"
          name="sourceReference"
          hint="For example 1496181133206-80ce9b88a853 or https://images.unsplash.com/photo-…"
          error={add.fieldErrors.sourceReference}
          required
        />
        <div className="grid gap-4 md:grid-cols-2">
          <AdminField label="Alt text" name="altText" error={add.fieldErrors.altText} />
          <AdminField as="select" label="Applies to" name="variantId" error={add.fieldErrors.variantId}>
            <option value="">All variants (shared)</option>
            {product.variants.map((v) => (
              <option key={v.variantId} value={v.variantId}>
                {v.sku}
              </option>
            ))}
          </AdminField>
        </div>
        <label className="inline-flex items-center gap-2 text-sm">
          <input type="checkbox" name="isPrimary" /> Make this the primary image
        </label>
        <button type="submit" className="btn btn-primary btn-sm w-fit" disabled={add.pending} aria-busy={add.pending || undefined}>
          {add.pending ? 'Adding…' : 'Add image'}
        </button>
      </form>
    </section>
  )
}

function DetailsPanel({ product, formData, reload }) {
  const [saved, setSaved] = useState(false)
  const { submit, pending, message, fieldErrors } = useSubmit(async (body) => {
    setSaved(false)
    await catalogAdminApi.updateProduct(product.productId, body)
    setSaved(true)
    reload()
  })
  return (
    <section aria-labelledby="details-title" className="stack rounded-lg border border-border p-4">
      <h3 id="details-title">Details</h3>
      <Notice error={message} success={saved ? 'Product saved.' : null} />
      <ProductForm
        key={product.updatedAt}
        product={product}
        types={formData.types}
        brands={formData.brands}
        categories={formData.categories}
        onSubmit={submit}
        pending={pending}
        fieldErrors={fieldErrors}
        submitLabel="Save details"
      />
    </section>
  )
}

export function ProductEditor({ productId }) {
  const result = useApiData((signal) => catalogAdminApi.getProduct(productId, signal), productId)
  const formData = useProductFormData()

  if (result.status === 'loading' || formData.status === 'loading') return <LoadingState label="Loading product…" />
  if (result.status === 'error') return <ErrorState error={result.error} onRetry={result.reload} />
  if (formData.status === 'error') return <ErrorState error={formData.error} onRetry={formData.reload} />

  const product = result.data
  const type = formData.types.find((t) => t.code === product.productTypeCode)
  return (
    <section aria-labelledby="editor-title" className="stack">
      <a href="#/admin/catalog" className="link w-fit text-sm">
        Back to products
      </a>
      <div className="flex flex-wrap items-baseline justify-between gap-2">
        <h2 id="editor-title">{product.name}</h2>
        {product.status === 'PUBLISHED' && (
          <a href={`#/product/${encodeURIComponent(product.slug)}`} className="link text-sm">
            View in store
          </a>
        )}
      </div>
      <StatusPanel product={product} reload={result.reload} />
      <DetailsPanel product={product} formData={formData} reload={result.reload} />
      <VariantsPanel product={product} type={type} reload={result.reload} />
      <MediaPanel product={product} reload={result.reload} />
    </section>
  )
}
