// Catalog API calls. Request/response shapes mirror the backend contracts under /api/catalog.
import { apiRequest } from '../../api/httpClient.js'

const ADMIN = '/catalog/admin'

/** Query string from an object, skipping empty values; keys keep their order for stable URLs. */
export function toQuery(params) {
  const entries = Object.entries(params ?? {}).filter(([, value]) => value !== undefined && value !== null && value !== '')
  return entries.length ? `?${new URLSearchParams(entries)}` : ''
}

const slugPath = (slug) => encodeURIComponent(slug)

export const catalogApi = {
  getCategories: (signal) => apiRequest('/catalog/categories', { signal }),
  listBrands: (params, signal) => apiRequest(`/catalog/brands${toQuery(params)}`, { signal }),
  getProductTypes: (signal) => apiRequest('/catalog/product-types', { signal }),
  /** `params`: q, category, brand, type, minPrice, maxPrice, sort, page, pageSize, and spec.<key>/opt.<key>. */
  searchProducts: (params, signal) => apiRequest(`/catalog/products${toQuery(params)}`, { signal }),
  getProduct: (slug, via, signal) => apiRequest(`/catalog/products/${slugPath(slug)}${toQuery({ via })}`, { signal }),
}

export const catalogAdminApi = {
  listProductTypes: (signal) => apiRequest('/catalog/product-types', { signal }),
  listBrands: (signal) => apiRequest(`${ADMIN}/brands?pageSize=50`, { signal }),
  createBrand: (body) => apiRequest(`${ADMIN}/brands`, { method: 'POST', body }),
  updateBrand: (id, body) => apiRequest(`${ADMIN}/brands/${id}`, { method: 'PUT', body }),
  archiveBrand: (id) => apiRequest(`${ADMIN}/brands/${id}/archive`, { method: 'POST' }),
  restoreBrand: (id) => apiRequest(`${ADMIN}/brands/${id}/restore`, { method: 'POST' }),

  listCategories: (signal) => apiRequest(`${ADMIN}/categories`, { signal }),
  createCategory: (body) => apiRequest(`${ADMIN}/categories`, { method: 'POST', body }),
  updateCategory: (id, body) => apiRequest(`${ADMIN}/categories/${id}`, { method: 'PUT', body }),
  setCategoryStatus: (id, status) => apiRequest(`${ADMIN}/categories/${id}/status`, { method: 'POST', body: { status } }),

  listProducts: (params, signal) => apiRequest(`${ADMIN}/products${toQuery(params)}`, { signal }),
  getProduct: (id, signal) => apiRequest(`${ADMIN}/products/${id}`, { signal }),
  createProduct: (body) => apiRequest(`${ADMIN}/products`, { method: 'POST', body }),
  updateProduct: (id, body) => apiRequest(`${ADMIN}/products/${id}`, { method: 'PUT', body }),
  publishProduct: (id) => apiRequest(`${ADMIN}/products/${id}/publish`, { method: 'POST' }),
  archiveProduct: (id) => apiRequest(`${ADMIN}/products/${id}/archive`, { method: 'POST' }),

  createVariant: (productId, body) => apiRequest(`${ADMIN}/products/${productId}/variants`, { method: 'POST', body }),
  updateVariant: (productId, variantId, body) =>
    apiRequest(`${ADMIN}/products/${productId}/variants/${variantId}`, { method: 'PUT', body }),
  activateVariant: (productId, variantId) =>
    apiRequest(`${ADMIN}/products/${productId}/variants/${variantId}/activate`, { method: 'POST' }),
  archiveVariant: (productId, variantId) =>
    apiRequest(`${ADMIN}/products/${productId}/variants/${variantId}/archive`, { method: 'POST' }),

  addMedia: (productId, body) => apiRequest(`${ADMIN}/products/${productId}/media`, { method: 'POST', body }),
  setPrimaryMedia: (productId, mediaId) => apiRequest(`${ADMIN}/products/${productId}/media/${mediaId}/primary`, { method: 'POST' }),
  retryMedia: (productId, mediaId) => apiRequest(`${ADMIN}/products/${productId}/media/${mediaId}/retry`, { method: 'POST' }),
  deleteMedia: (productId, mediaId) => apiRequest(`${ADMIN}/products/${productId}/media/${mediaId}`, { method: 'DELETE' }),
}
