import { catalogAdminApi } from '../catalogApi.js'
import { useApiData } from '../useApiData.js'

/** Loads what product forms need: product types, brands and the category list. */
export function useProductFormData() {
  const types = useApiData((signal) => catalogAdminApi.listProductTypes(signal), 'admin-types')
  const brands = useApiData((signal) => catalogAdminApi.listBrands(signal), 'admin-brands')
  const categories = useApiData((signal) => catalogAdminApi.listCategories(signal), 'admin-categories')
  const all = [types, brands, categories]
  const error = all.find((r) => r.status === 'error')
  return {
    status: error ? 'error' : all.every((r) => r.status === 'ready') ? 'ready' : 'loading',
    error: error?.error,
    reload: () => all.forEach((r) => r.reload()),
    types: types.data ?? [],
    brands: brands.data?.items ?? [],
    categories: categories.data ?? [],
  }
}
