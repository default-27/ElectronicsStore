// Plain helpers for the catalog admin forms (kept apart from components for fast refresh).

/** Empty strings become undefined so optional fields are omitted from requests. */
export function blankToUndefined(value) {
  return value === '' || value === null ? undefined : value
}

/** Depth of each category in the flat admin list (parents come before children). */
export function categoryDepths(categories) {
  const depth = new Map()
  for (const category of categories) {
    depth.set(category.categoryId, category.parentCategoryId ? (depth.get(category.parentCategoryId) ?? 0) + 1 : 0)
  }
  return depth
}

/**
 * Reads the generated inputs into a JSON object, converting numbers and booleans; blanks are omitted.
 * Values that do not parse are sent as text so the server reports a precise validation error.
 */
export function readAttributes(form, attributes, prefix) {
  const data = new FormData(form)
  const result = {}
  for (const attribute of attributes) {
    const raw = data.get(`${prefix}${attribute.key}`)?.toString().trim()
    if (!raw) continue
    if (attribute.kind === 'boolean') {
      result[attribute.key] = raw === 'true'
    } else if (attribute.kind === 'integer' || attribute.kind === 'number') {
      const parsed = Number(raw)
      result[attribute.key] = Number.isFinite(parsed) ? parsed : raw
    } else {
      result[attribute.key] = raw
    }
  }
  return result
}
