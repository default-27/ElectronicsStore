// Categories and brands tabs.
import { useState } from 'react'
import { formValues, useSubmit } from '../../../components/formState.js'
import { catalogAdminApi } from '../catalogApi.js'
import { ErrorState, LoadingState } from '../StatusViews.jsx'
import { useApiData } from '../useApiData.js'
import { AdminField, Notice } from './adminForms.jsx'
import { blankToUndefined, categoryDepths } from './adminValues.js'

const CATEGORY_STATUSES = ['ACTIVE', 'HIDDEN', 'ARCHIVED']

function CategoryForm({ categories, category, onDone }) {
  const { submit, pending, message, fieldErrors } = useSubmit(async (values) => {
    const body = {
      name: values.name,
      slug: blankToUndefined(values.slug),
      description: blankToUndefined(values.description),
      parentCategoryId: blankToUndefined(values.parentCategoryId),
      displayOrder: values.displayOrder === '' ? undefined : Number(values.displayOrder),
    }
    if (category) {
      await catalogAdminApi.updateCategory(category.categoryId, body)
    } else {
      await catalogAdminApi.createCategory(body)
    }
    onDone()
  })
  const depths = categoryDepths(categories)

  return (
    <form
      aria-label={category ? `Edit ${category.name}` : 'Add category'}
      className="stack rounded-lg border border-border p-4"
      noValidate
      onSubmit={(event) => {
        event.preventDefault()
        submit(formValues(event.currentTarget))
      }}
    >
      <h3>{category ? `Edit ${category.name}` : 'Add a category'}</h3>
      <Notice error={message} />
      <div className="grid gap-4 md:grid-cols-2">
        <AdminField label="Name *" name="name" defaultValue={category?.name ?? ''} error={fieldErrors.name} required />
        <AdminField label="URL slug" name="slug" defaultValue={category?.slug ?? ''} error={fieldErrors.slug} hint="Leave blank to derive it from the name." />
        <AdminField as="select" label="Parent" name="parentCategoryId" defaultValue={category?.parentCategoryId ?? ''} error={fieldErrors.parentCategoryId}>
          <option value="">None (top level)</option>
          {categories
            .filter((c) => c.categoryId !== category?.categoryId)
            .map((c) => (
              <option key={c.categoryId} value={c.categoryId}>
                {'— '.repeat(depths.get(c.categoryId) ?? 0)}
                {c.name}
              </option>
            ))}
        </AdminField>
        <AdminField label="Display order" name="displayOrder" inputMode="numeric" defaultValue={category?.displayOrder ?? ''} error={fieldErrors.displayOrder} />
      </div>
      <AdminField as="textarea" rows={2} label="Description" name="description" defaultValue={category?.description ?? ''} error={fieldErrors.description} />
      <div className="cluster">
        <button type="submit" className="btn btn-primary btn-sm" disabled={pending} aria-busy={pending || undefined}>
          {pending ? 'Saving…' : category ? 'Save category' : 'Add category'}
        </button>
        {category && (
          <button type="button" className="btn btn-ghost btn-sm" onClick={() => onDone(true)}>
            Cancel
          </button>
        )}
      </div>
    </form>
  )
}

export function CategoriesAdmin() {
  const result = useApiData((signal) => catalogAdminApi.listCategories(signal), 'admin-categories-tab')
  const [editing, setEditing] = useState(null)
  const [formKey, setFormKey] = useState(0)
  const status = useSubmit(async (id, value) => {
    await catalogAdminApi.setCategoryStatus(id, value)
    result.reload()
  })

  if (result.status === 'loading') return <LoadingState label="Loading categories…" />
  if (result.status === 'error') return <ErrorState error={result.error} onRetry={result.reload} />
  const categories = result.data
  const depths = categoryDepths(categories)
  const done = () => {
    setEditing(null)
    setFormKey((k) => k + 1)
    result.reload()
  }

  return (
    <div className="stack">
      <Notice error={status.message} />
      {categories.length === 0 ? (
        <p className="text-ink-muted">No categories yet.</p>
      ) : (
        <table className="w-full text-left text-sm">
          <caption className="sr-only">Categories</caption>
          <thead>
            <tr className="border-b border-border">
              <th scope="col" className="py-2 pr-3">Name</th>
              <th scope="col" className="py-2 pr-3">Slug</th>
              <th scope="col" className="py-2 pr-3">Published products</th>
              <th scope="col" className="py-2 pr-3">Status</th>
              <th scope="col" className="py-2 pr-3">
                <span className="sr-only">Actions</span>
              </th>
            </tr>
          </thead>
          <tbody>
            {categories.map((c) => (
              <tr key={c.categoryId} className="border-b border-border">
                <td className="py-2 pr-3" style={{ paddingLeft: `${(depths.get(c.categoryId) ?? 0) * 1.25}rem` }}>
                  {c.name}
                </td>
                <td className="py-2 pr-3 font-mono">{c.slug}</td>
                <td className="py-2 pr-3">{c.productCount}</td>
                <td className="py-2 pr-3">
                  <label className="sr-only" htmlFor={`status-${c.categoryId}`}>
                    Status of {c.name}
                  </label>
                  <select
                    id={`status-${c.categoryId}`}
                    className="field-input w-auto"
                    value={c.status}
                    disabled={status.pending}
                    onChange={(e) => status.submit(c.categoryId, e.target.value)}
                  >
                    {CATEGORY_STATUSES.map((s) => (
                      <option key={s} value={s}>
                        {s.toLowerCase()}
                      </option>
                    ))}
                  </select>
                </td>
                <td className="py-2 pr-3">
                  <button type="button" className="btn btn-ghost btn-sm" onClick={() => setEditing(c)}>
                    Edit <span className="sr-only">{c.name}</span>
                  </button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
      {editing ? (
        <CategoryForm key={`edit-${editing.categoryId}`} categories={categories} category={editing} onDone={done} />
      ) : (
        <CategoryForm key={`new-${formKey}`} categories={categories} onDone={done} />
      )}
    </div>
  )
}

export function BrandsAdmin() {
  const result = useApiData((signal) => catalogAdminApi.listBrands(signal), 'admin-brands-tab')
  const [formKey, setFormKey] = useState(0)
  const create = useSubmit(async (values) => {
    await catalogAdminApi.createBrand({ name: values.name, slug: blankToUndefined(values.slug) })
    setFormKey((k) => k + 1)
    result.reload()
  })
  const toggle = useSubmit(async (brand) => {
    if (brand.status === 'ACTIVE') {
      if (!window.confirm(`Archive ${brand.name}? It can no longer be assigned to products.`)) return
      await catalogAdminApi.archiveBrand(brand.brandId)
    } else {
      await catalogAdminApi.restoreBrand(brand.brandId)
    }
    result.reload()
  })

  if (result.status === 'loading') return <LoadingState label="Loading brands…" />
  if (result.status === 'error') return <ErrorState error={result.error} onRetry={result.reload} />

  return (
    <div className="stack">
      <Notice error={toggle.message} />
      <ul className="stack-sm">
        {result.data.items.map((brand) => (
          <li key={brand.brandId} className="flex items-center justify-between gap-3 border-b border-border py-2">
            <span>
              {brand.name} <span className="font-mono text-xs text-ink-muted">{brand.slug}</span>
              {brand.status !== 'ACTIVE' && <span className="badge ml-2">Archived</span>}
            </span>
            <button type="button" className="btn btn-outline btn-sm" disabled={toggle.pending} onClick={() => toggle.submit(brand)}>
              {brand.status === 'ACTIVE' ? 'Archive' : 'Restore'} <span className="sr-only">{brand.name}</span>
            </button>
          </li>
        ))}
      </ul>
      <form
        key={formKey}
        aria-label="Add brand"
        className="stack rounded-lg border border-border p-4"
        noValidate
        onSubmit={(event) => {
          event.preventDefault()
          create.submit(formValues(event.currentTarget))
        }}
      >
        <h3>Add a brand</h3>
        <Notice error={create.message} />
        <div className="grid gap-4 md:grid-cols-2">
          <AdminField label="Name *" name="name" error={create.fieldErrors.name} required />
          <AdminField label="URL slug" name="slug" error={create.fieldErrors.slug} hint="Leave blank to derive it from the name." />
        </div>
        <button type="submit" className="btn btn-primary btn-sm w-fit" disabled={create.pending} aria-busy={create.pending || undefined}>
          {create.pending ? 'Adding…' : 'Add brand'}
        </button>
      </form>
    </div>
  )
}
