import { createContext, useContext } from 'react'

export const DemoCartContext = createContext(null)

/**
 * Client-only stand-in for the shared Cart (Phase 04): keeps a count and an announcement in memory.
 * Nothing is persisted or sent to the server.
 */
export function useDemoCart() {
  const context = useContext(DemoCartContext)
  if (!context) {
    throw new Error('useDemoCart must be used inside <DemoCartProvider>.')
  }
  return context
}
