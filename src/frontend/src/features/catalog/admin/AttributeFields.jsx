// Specification / option inputs generated from a ProductType definition (GET /api/catalog/product-types).
import { AdminField } from './adminForms.jsx'

function labelOf(attribute) {
  const unit = attribute.unit ? ` (${attribute.unit})` : ''
  return `${attribute.label}${unit}${attribute.required ? ' *' : ''}`
}

function hintOf(attribute) {
  if (attribute.min != null && attribute.max != null) return `${attribute.min}–${attribute.max}`
  return undefined
}

/** Inputs are named `${prefix}${key}`; read them back with `readAttributes`. */
export function AttributeFields({ attributes, prefix, values = {}, error }) {
  if (!attributes.length) {
    return null
  }
  return (
    <div className="stack">
      {attributes.map((attribute) => {
        const name = `${prefix}${attribute.key}`
        const current = values[attribute.key]
        if (attribute.kind === 'choice' || attribute.kind === 'boolean') {
          const options = attribute.kind === 'boolean' ? ['true', 'false'] : attribute.allowedValues ?? []
          return (
            <AdminField key={name} as="select" label={labelOf(attribute)} name={name} defaultValue={current === undefined ? '' : String(current)}>
              <option value="">{attribute.required ? 'Choose…' : 'Not set'}</option>
              {options.map((option) => (
                <option key={option} value={option}>
                  {attribute.kind === 'boolean' ? (option === 'true' ? 'Yes' : 'No') : option}
                </option>
              ))}
            </AdminField>
          )
        }
        return (
          <AdminField
            key={name}
            label={labelOf(attribute)}
            name={name}
            hint={hintOf(attribute)}
            defaultValue={current ?? ''}
            inputMode={attribute.kind === 'text' ? undefined : 'decimal'}
          />
        )
      })}
      {error && <p className="field-error">{error}</p>}
    </div>
  )
}
