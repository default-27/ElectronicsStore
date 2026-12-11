import { act, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it } from 'vitest'
import { clearCsrfToken } from '../../api/httpClient.js'
import { AuthProvider } from '../../auth/AuthContext.jsx'
import { json, mockApi, PROFILE, SIGNED_OUT } from '../../test/mockApi.js'
import { LoginPage, RegisterPage, ResetPasswordPage } from './AuthPages.jsx'

function renderWithAuth(ui) {
  return render(<AuthProvider>{ui}</AuthProvider>)
}

function fill(label, value) {
  fireEvent.change(screen.getByLabelText(label), { target: { value } })
}

describe('LoginPage', () => {
  beforeEach(() => {
    clearCsrfToken()
    window.location.hash = '#/login'
  })

  it('validates required fields without calling the server', async () => {
    const calls = mockApi(SIGNED_OUT)
    renderWithAuth(<LoginPage params={{}} />)

    fireEvent.click(screen.getByRole('button', { name: 'Sign in' }))

    expect(await screen.findByText('Email is required.')).toBeInTheDocument()
    expect(screen.getByLabelText('Email')).toHaveAttribute('aria-invalid', 'true')
    expect(calls.some((c) => c.key === 'POST /api/accounts/login')).toBe(false)
  })

  it('shows the generic credentials error', async () => {
    mockApi({
      ...SIGNED_OUT,
      'POST /api/accounts/login': () => json(401, { code: 'invalid_credentials', detail: 'Email or password is incorrect.' }),
    })
    renderWithAuth(<LoginPage params={{}} />)

    fill('Email', 'jane@example.com')
    fill('Password', 'wrong-password')
    fireEvent.click(screen.getByRole('button', { name: 'Sign in' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Email or password is incorrect.')
  })

  it('offers verification when the email is not verified', async () => {
    mockApi({
      ...SIGNED_OUT,
      'POST /api/accounts/login': () => json(403, { code: 'email_not_verified', detail: 'Verify your email address before signing in.' }),
    })
    renderWithAuth(<LoginPage params={{}} />)

    fill('Email', 'jane@example.com')
    fill('Password', 'Sup3r-secret')
    fireEvent.click(screen.getByRole('button', { name: 'Sign in' }))

    expect(await screen.findByRole('link', { name: 'Verify your email address' })).toHaveAttribute(
      'href',
      '#/verify-email?email=jane%40example.com',
    )
  })

  it('shows how long to wait when rate limited', async () => {
    mockApi({ ...SIGNED_OUT, 'POST /api/accounts/login': () => json(429, { code: 'rate_limited' }, { 'Retry-After': '30' }) })
    renderWithAuth(<LoginPage params={{}} />)

    fill('Email', 'jane@example.com')
    fill('Password', 'Sup3r-secret')
    fireEvent.click(screen.getByRole('button', { name: 'Sign in' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Too many attempts. Try again in 30 seconds.')
  })

  it('ignores duplicate submits and signs in once', async () => {
    let release
    const pendingLogin = new Promise((resolve) => {
      release = resolve
    })
    const calls = mockApi({
      ...SIGNED_OUT,
      'POST /api/accounts/login': () => pendingLogin.then(() => json(200, { userId: 'u1', roles: ['CUSTOMER'] })),
      'GET /api/accounts/profile': [() => json(401, {}), () => json(200, PROFILE)],
    })
    renderWithAuth(<LoginPage params={{}} />)

    fill('Email', 'jane@example.com')
    fill('Password', 'Sup3r-secret')
    const button = screen.getByRole('button', { name: 'Sign in' })
    fireEvent.click(button)
    fireEvent.click(button)

    expect(await screen.findByRole('button', { name: 'Signing in…' })).toBeDisabled()
    await act(async () => release())

    await waitFor(() => expect(window.location.hash).toBe('#/account'))
    expect(calls.filter((c) => c.key === 'POST /api/accounts/login')).toHaveLength(1)
  })
})

describe('RegisterPage', () => {
  beforeEach(() => {
    clearCsrfToken()
    window.location.hash = '#/register'
  })

  it('shows server validation errors next to the field', async () => {
    mockApi({
      ...SIGNED_OUT,
      'POST /api/accounts/register': () =>
        json(409, { code: 'email_taken', detail: 'An account with this email already exists.' }),
    })
    renderWithAuth(<RegisterPage />)

    fill('First name', 'Jane')
    fill('Last name', 'Doe')
    fill('Email', 'jane@example.com')
    fill('Password', 'Sup3r-secret')
    fireEvent.click(screen.getByRole('button', { name: 'Create account' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('An account with this email already exists.')
  })

  it('associates field errors with inputs and continues to verification on success', async () => {
    const calls = mockApi({
      ...SIGNED_OUT,
      'POST /api/accounts/register': [
        () => json(400, { code: 'phone_invalid', errors: { phone: ['Phone number must be in international format.'] } }),
        () => json(201, { userId: 'u1', email: 'jane@example.com' }),
      ],
    })
    renderWithAuth(<RegisterPage />)

    fill('First name', 'Jane')
    fill('Last name', 'Doe')
    fill('Email', 'jane@example.com')
    fill('Password', 'Sup3r-secret')
    fill('Phone (optional)', '0791234567')
    fireEvent.click(screen.getByRole('button', { name: 'Create account' }))

    const phone = screen.getByLabelText('Phone (optional)')
    await waitFor(() => expect(phone).toHaveAttribute('aria-invalid', 'true'))
    expect(phone).toHaveAccessibleDescription(/Phone number must be in international format\./)

    fill('Phone (optional)', '')
    fireEvent.click(screen.getByRole('button', { name: 'Create account' }))

    await waitFor(() => expect(window.location.hash).toBe('#/verify-email?email=jane%40example.com&registered=1'))
    const body = JSON.parse(calls.filter((c) => c.key === 'POST /api/accounts/register')[1].init.body)
    expect(body).toMatchObject({ email: 'jane@example.com', firstName: 'Jane', phone: null })
  })
})

describe('ResetPasswordPage', () => {
  beforeEach(() => clearCsrfToken())

  it('requires a complete link and matching passwords', async () => {
    mockApi(SIGNED_OUT)
    const { unmount } = renderWithAuth(<ResetPasswordPage params={{}} />)
    expect(screen.getByRole('alert')).toHaveTextContent('This reset link is incomplete.')
    unmount()

    renderWithAuth(<ResetPasswordPage params={{ email: 'jane@example.com', token: 't' }} />)
    fill('New password', 'Sup3r-secret')
    fill('Confirm new password', 'different-1')
    fireEvent.click(screen.getByRole('button', { name: 'Set new password' }))

    expect(await screen.findByText('Passwords do not match.')).toBeInTheDocument()
  })
})
