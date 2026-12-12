// Loads the public category tree once for the header, footer and home page.
import { useMemo } from 'react'
import { catalogApi } from './catalogApi.js'
import { CatalogNavContext } from './catalogNavState.js'
import { useApiData } from './useApiData.js'

export function CatalogNavProvider({ children }) {
  const { status, data, error, reload } = useApiData((signal) => catalogApi.getCategories(signal), 'categories')
  const value = useMemo(() => ({ status, categories: data ?? [], error, reload }), [status, data, error, reload])
  return <CatalogNavContext.Provider value={value}>{children}</CatalogNavContext.Provider>
}
