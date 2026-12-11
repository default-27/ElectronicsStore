// Who is signed in, as the server says. Roles and identity always come from the API, never
// from client-side storage; the session itself lives in HttpOnly cookies.
import { useCallback, useEffect, useMemo, useState } from 'react'
import { ApiError, onSessionExpired } from '../api/httpClient.js'
import { accountsApi } from '../features/accounts/accountsApi.js'
import { AuthContext } from './useAuth.js'

export function AuthProvider({ children }) {
  const [state, setState] = useState({ status: 'loading', profile: null })

  const applyProfile = useCallback((profile) => {
    setState({ status: 'signed-in', profile })
    return profile
  }, [])

  const applyProfileError = useCallback((error) => {
    if (error?.name === 'AbortError') {
      return null
    }
    if (!(error instanceof ApiError) || error.status !== 401) {
      console.warn('Could not load the profile.', error?.status ?? '')
    }
    setState({ status: 'signed-out', profile: null })
    return null
  }, [])

  const loadProfile = useCallback(
    (signal) => accountsApi.getProfile(signal).then(applyProfile, applyProfileError),
    [applyProfile, applyProfileError],
  )

  useEffect(() => {
    const controller = new AbortController()
    accountsApi.getProfile(controller.signal).then(applyProfile, applyProfileError)
    return () => controller.abort()
  }, [applyProfile, applyProfileError])

  useEffect(() => onSessionExpired(() => setState({ status: 'signed-out', profile: null })), [])

  const value = useMemo(
    () => ({
      ...state,
      signIn: async (email, password) => {
        await accountsApi.login(email, password, navigator.userAgent.slice(0, 160))
        return loadProfile()
      },
      signOut: async () => {
        try {
          await accountsApi.logout()
        } finally {
          setState({ status: 'signed-out', profile: null })
        }
      },
      signOutEverywhere: async () => {
        try {
          await accountsApi.logoutAll()
        } finally {
          setState({ status: 'signed-out', profile: null })
        }
      },
      /** The server revoked this session (password/email change, deletion). */
      markSignedOut: () => setState({ status: 'signed-out', profile: null }),
      setProfile: (profile) => setState({ status: 'signed-in', profile }),
    }),
    [state, loadProfile],
  )

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}
