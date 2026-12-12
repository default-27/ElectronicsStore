// Listing URL <-> API query mapping (route params are the source of truth for filters, sort and page).

export const SORTS = [
  { value: 'relevance', label: 'Best match', needsQuery: true },
  { value: 'newest', label: 'Newest' },
  { value: 'price_asc', label: 'Price: low to high' },
  { value: 'price_desc', label: 'Price: high to low' },
  { value: 'name', label: 'Name' },
]

const BASE_KEYS = ['q', 'type', 'brand', 'minPrice', 'maxPrice', 'sort', 'page']
const isAttributeKey = (key) => key.startsWith('spec.') || key.startsWith('opt.')

/** Route query → API query, in a stable key order (base keys, then sorted attribute filters). */
export function searchParamsFor(scope, routeParams) {
  const params = {}
  for (const key of BASE_KEYS) {
    if (scope.kind === 'brand' && key === 'brand') continue
    if (routeParams[key]) params[key] = routeParams[key]
  }
  if (scope.kind === 'category') params.category = scope.slug
  if (scope.kind === 'brand') params.brand = scope.slug
  for (const key of Object.keys(routeParams).filter(isAttributeKey).sort()) {
    if (routeParams[key]) params[key] = routeParams[key]
  }
  return params
}

export function pathOf(scope) {
  switch (scope.kind) {
    case 'category':
      return `/category/${encodeURIComponent(scope.slug)}`
    case 'brand':
      return `/brand/${encodeURIComponent(scope.slug)}`
    case 'search':
      return '/search'
    default:
      return '/products'
  }
}
