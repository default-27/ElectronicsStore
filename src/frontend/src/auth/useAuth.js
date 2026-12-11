import { createContext, useContext } from 'react'

export const AuthContext = createContext(null)

/** Current authentication state and actions from the nearest <AuthProvider>. */
export function useAuth() {
  const context = useContext(AuthContext)
  if (!context) {
    throw new Error('useAuth must be used inside <AuthProvider>.')
  }
  return context
}
