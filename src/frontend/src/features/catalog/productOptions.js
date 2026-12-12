// Variant option helpers for the product page.

export function formatAttributeValue(attribute, value) {
  if (value === null || value === undefined) {
    return null
  }
  if (attribute?.kind === 'boolean') {
    return value ? 'Yes' : 'No'
  }
  return attribute?.unit ? `${value} ${attribute.unit}` : String(value)
}

export const sameValue = (a, b) => String(a) === String(b)

/** Picks the variant matching `selection`; falls back to one matching the option just changed. */
export function findVariant(variants, selection, changedKey) {
  const exact = variants.find((v) => Object.entries(selection).every(([key, value]) => sameValue(v.optionValues[key], value)))
  if (exact || !changedKey) {
    return exact ?? null
  }
  return variants.find((v) => sameValue(v.optionValues[changedKey], selection[changedKey])) ?? null
}
