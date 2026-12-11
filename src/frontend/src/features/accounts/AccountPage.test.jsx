import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it } from 'vitest'
import { clearCsrfToken } from '../../api/httpClient.js'
import { AuthProvider } from '../../auth/AuthContext.jsx'
import { CSRF, json, mockApi, PROFILE, SIGNED_OUT } from '../../test/mockApi.js'
import { AccountPage } from './AccountPage.jsx'

const SESSIONS = {
  items: [
    { sessionId: 's1', deviceName: 'Laptop', createdAt: '2026-01-01T10:00:00Z', isCurrent: true },
    { sessionId: 's2', deviceName: 'Phone', createdAt: '2026-01-02T10:00:00Z', isCurrent: false },
  ],
  page: 1,
  pageSize: 20,
  totalCount: 2,
}

const SIGNED_IN = {
  ...CSRF,
  'GET /api/accounts/profile': () => json(200, PROFILE),
  'GET /api/accounts/addresses': () => json(200, { items: [], page: 1, pageSize: 20, totalCount: 0 }),
  'GET /api/accounts/sessions': () => json(200, SESSIONS),
}

describe('AccountPage', () => {
  beforeEach(() => clearCsrfToken())

  it('asks anonymous visitors to sign in', async () => {
    mockApi(SIGNED_OUT)
    render(
      <AuthProvider>
        <AccountPage />
      </AuthProvider>,
    )

    expect(await screen.findByRole('link', { name: 'Sign in' })).toHaveAttribute('href', '#/login')
  })

  it('shows the profile, an empty address list and the signed-in devices', async () => {
    mockApi(SIGNED_IN)
    render(
      <AuthProvider>
        <AccountPage />
      </AuthProvider>,
    )

    expect(await screen.findByText('jane@example.com')).toBeInTheDocument()
    expect(await screen.findByText('You have no saved addresses yet.')).toBeInTheDocument()
    const devices = screen.getByRole('region', { name: 'Signed-in devices' })
    expect(await within(devices).findByText('Phone')).toBeInTheDocument()
    expect(within(devices).getByText('This device')).toBeInTheDocument()
  })

  it('revokes another device and reloads the list', async () => {
    const calls = mockApi({
      ...SIGNED_IN,
      'GET /api/accounts/sessions': [() => json(200, SESSIONS), () => json(200, { ...SESSIONS, items: [SESSIONS.items[0]], totalCount: 1 })],
      'DELETE /api/accounts/sessions/s2': () => new Response(null, { status: 204 }),
    })
    render(
      <AuthProvider>
        <AccountPage />
      </AuthProvider>,
    )

    const devices = await screen.findByRole('region', { name: 'Signed-in devices' })
    fireEvent.click(await within(devices).findByRole('button', { name: 'Sign out device' }))

    await waitFor(() => expect(within(devices).queryByText('Phone')).not.toBeInTheDocument())
    const revoke = calls.find((c) => c.key === 'DELETE /api/accounts/sessions/s2')
    expect(revoke.init.headers['X-CSRF-TOKEN']).toBe('csrf-1')
  })

  it('shows address validation errors from the server', async () => {
    mockApi({
      ...SIGNED_IN,
      'POST /api/accounts/addresses': () =>
        json(400, { code: 'country_code_invalid', errors: { countryCode: ['Country must be a two-letter ISO 3166-1 code.'] } }),
    })
    render(
      <AuthProvider>
        <AccountPage />
      </AuthProvider>,
    )

    fireEvent.click(await screen.findByRole('button', { name: 'Add address' }))
    const form = screen.getByRole('form', { name: 'New address' })
    fireEvent.change(within(form).getByLabelText('Country code'), { target: { value: 'X' } })
    fireEvent.click(within(form).getByRole('button', { name: 'Save address' }))

    expect(await within(form).findByText('Country must be a two-letter ISO 3166-1 code.')).toBeInTheDocument()
  })
})
