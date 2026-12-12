import { createContext, useContext } from 'react'

export const CatalogNavContext = createContext({ status: 'ready', categories: [], error: null, reload: () => {} })

/** Public category tree: `{ status, categories, error, reload }` (top-level nodes with nested `children`). */
export function useCatalogNav() {
  return useContext(CatalogNavContext)
}
