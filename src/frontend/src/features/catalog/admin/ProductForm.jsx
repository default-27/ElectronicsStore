// Product details form used for both creating and editing a product.
import { useState } from 'react'
import { formValues } from '../../../components/formState.js'
import { AttributeFields } from './AttributeFields.jsx'
import { AdminField } from './adminForms.jsx'
import { blankToUndefined, categoryDepths, readAttributes } from './adminValues.js'

export function ProductForm({ product, types, brands, categories, onSubmit, pending, fieldErrors = {}, submitLabel }) {
  const [typeCode, setTypeCode] = useState(product?.productTypeCode ?? '')
  const type = types.find((t) => t.code === typeCode)
  const depths = categoryDepths(categories)
  const selectableBrands = brands.filter((b) => b.status === 'ACTIVE' || b.brandId === product?.brandId)
  const selectedCategories = new Set(product?.categoryIds ?? [])

  const handleSubmit = (event) => {
    event.preventDefault()
    const form = event.currentTarget
    const values = formValues(form)
    const categoryIds = new FormData(form).getAll('categoryIds').map(String)
    onSubmit({
      productTypeCode: typeCode,
      brandId: blankToUndefined(values.brandId),
      name: values.name,
      slug: blankToUndefined(values.slug),
      description: blankToUndefined(values.description),
      modelName: blankToUndefined(values.modelName),
      modelNumber: blankToUndefined(values.modelNumber),
      specifications: type ? readAttributes(form, type.specifications, 'spec.') : {},
      categoryIds,
    })
  }

  return (
    <form className="stack" onSubmit={handleSubmit} aria-label={submitLabel} noValidate>
      {product ? (
        <p className="text-sm text-ink-muted">
          Product type: <strong>{type?.displayName ?? product.productTypeCode}</strong> (cannot be changed)
        </p>
      ) : (
        <AdminField
          as="select"
          label="Product type *"
          name="productTypeCode"
          value={typeCode}
          onChange={(e) => setTypeCode(e.target.value)}
          error={fieldErrors.productTypeCode}
          required
        >
          <option value="">Choose a type…</option>
          {types.map((t) => (
            <option key={t.code} value={t.code}>
              {t.displayName}
            </option>
          ))}
        </AdminField>
      )}
      <div className="grid gap-4 md:grid-cols-2">
        <AdminField label="Name *" name="name" defaultValue={product?.name ?? ''} error={fieldErrors.name} required maxLength={200} />
        <AdminField
          label="URL slug"
          name="slug"
          defaultValue={product?.slug ?? ''}
          error={fieldErrors.slug}
          hint="Lower-case letters, digits and hyphens. Leave blank to derive it from the name."
        />
        <AdminField as="select" label="Brand" name="brandId" defaultValue={product?.brandId ?? ''} error={fieldErrors.brandId}>
          <option value="">No brand</option>
          {selectableBrands.map((b) => (
            <option key={b.brandId} value={b.brandId}>
              {b.name}
              {b.status !== 'ACTIVE' ? ' (archived)' : ''}
            </option>
          ))}
        </AdminField>
        <AdminField label="Model name" name="modelName" defaultValue={product?.modelName ?? ''} error={fieldErrors.modelName} />
        <AdminField label="Model number" name="modelNumber" defaultValue={product?.modelNumber ?? ''} error={fieldErrors.modelNumber} />
      </div>
      <AdminField as="textarea" rows={4} label="Description" name="description" defaultValue={product?.description ?? ''} error={fieldErrors.description} />

      <fieldset className="stack-sm">
        <legend className="field-label">Categories</legend>
        {categories.length === 0 && <p className="text-sm text-ink-muted">No categories yet.</p>}
        <ul className="grid gap-1 sm:grid-cols-2">
          {categories.map((c) => (
            <li key={c.categoryId} style={{ paddingLeft: `${(depths.get(c.categoryId) ?? 0) * 1.25}rem` }}>
              <label className="inline-flex items-center gap-2 text-sm">
                <input
                  type="checkbox"
                  name="categoryIds"
                  value={c.categoryId}
                  defaultChecked={selectedCategories.has(c.categoryId)}
                  disabled={c.status === 'ARCHIVED' && !selectedCategories.has(c.categoryId)}
                />
                {c.name}
                {c.status !== 'ACTIVE' && <span className="text-xs text-ink-muted">({c.status.toLowerCase()})</span>}
              </label>
            </li>
          ))}
        </ul>
        {fieldErrors.categoryIds && <p className="field-error">{fieldErrors.categoryIds}</p>}
      </fieldset>

      {type && (
        <fieldset className="stack-sm">
          <legend className="field-label">Specifications</legend>
          {type.specifications.length === 0 && <p className="text-sm text-ink-muted">This product type has no specifications.</p>}
          <AttributeFields attributes={type.specifications} prefix="spec." values={product?.specifications} error={fieldErrors.specifications} />
        </fieldset>
      )}

      <button type="submit" className="btn btn-primary w-fit" disabled={pending} aria-busy={pending || undefined}>
        {pending ? 'Saving…' : submitLabel}
      </button>
    </form>
  )
}
