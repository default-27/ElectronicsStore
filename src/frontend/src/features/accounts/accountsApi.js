// Accounts API calls. Request/response shapes mirror the backend contracts under /api/accounts.
import { apiRequest, clearCsrfToken } from '../../api/httpClient.js'

/** Runs a request that changes who is signed in, then drops the CSRF token tied to the old identity. */
async function changingIdentity(request) {
  try {
    return await request
  } finally {
    clearCsrfToken()
  }
}

export const accountsApi = {
  register: (data) => apiRequest('/accounts/register', { method: 'POST', body: data }),
  verifyEmail: (email, code) => apiRequest('/accounts/verify-email', { method: 'POST', body: { email, code } }),
  resendVerification: (email) => apiRequest('/accounts/verification/resend', { method: 'POST', body: { email } }),
  login: (email, password, deviceName) =>
    changingIdentity(apiRequest('/accounts/login', { method: 'POST', body: { email, password, deviceName } })),
  logout: () => changingIdentity(apiRequest('/accounts/logout', { method: 'POST' })),
  logoutAll: () => changingIdentity(apiRequest('/accounts/logout-all', { method: 'POST' })),
  forgotPassword: (email) => apiRequest('/accounts/password/forgot', { method: 'POST', body: { email } }),
  resetPassword: (email, token, newPassword) =>
    apiRequest('/accounts/password/reset', { method: 'POST', body: { email, token, newPassword } }),
  changePassword: (currentPassword, newPassword) =>
    changingIdentity(apiRequest('/accounts/password/change', { method: 'POST', body: { currentPassword, newPassword } })),
  requestEmailChange: (newEmail, currentPassword) =>
    changingIdentity(apiRequest('/accounts/email/change', { method: 'POST', body: { newEmail, currentPassword } })),
  confirmEmailChange: (currentEmail, code) =>
    apiRequest('/accounts/email/confirm', { method: 'POST', body: { currentEmail, code } }),
  getProfile: (signal) => apiRequest('/accounts/profile', { signal }),
  updateProfile: (firstName, lastName) => apiRequest('/accounts/profile', { method: 'PUT', body: { firstName, lastName } }),
  setPhone: (phone) => apiRequest('/accounts/profile/phone', { method: 'PUT', body: { phone } }),
  removePhone: () => apiRequest('/accounts/profile/phone', { method: 'DELETE' }),
  deleteAccount: (currentPassword) =>
    changingIdentity(apiRequest('/accounts/account/delete', { method: 'POST', body: { currentPassword } })),
  listSessions: (signal) => apiRequest('/accounts/sessions', { signal }),
  revokeSession: (sessionId) => apiRequest(`/accounts/sessions/${encodeURIComponent(sessionId)}`, { method: 'DELETE' }),
  listAddresses: (signal) => apiRequest('/accounts/addresses', { signal }),
  createAddress: (address) => apiRequest('/accounts/addresses', { method: 'POST', body: address }),
  updateAddress: (id, address) => apiRequest(`/accounts/addresses/${encodeURIComponent(id)}`, { method: 'PUT', body: address }),
  deleteAddress: (id) => apiRequest(`/accounts/addresses/${encodeURIComponent(id)}`, { method: 'DELETE' }),
  setDefaultAddress: (id) => apiRequest(`/accounts/addresses/${encodeURIComponent(id)}/default`, { method: 'POST' }),
}
