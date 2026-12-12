import { act, fireEvent, render, screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it } from 'vitest'
import { clearCsrfToken } from './api/httpClient.js'
import App from './App.jsx'
import { CATALOG_HOME } from './test/catalogFixtures.js'
import { json, mockApi, PROFILE, SIGNED_OUT } from './test/mockApi.js'

async function goTo(hash) {
  await act(async () => {
    window.location.hash = hash
    window.dispatchEvent(new HashChangeEvent('hashchange'))
  })
}

describe('App shell', () => {
  beforeEach(() => {
    clearCsrfToken()
    window.location.hash = ''
  })

  it('renders the storefront landmarks and the home page at the root route', async () => {
    mockApi({ ...SIGNED_OUT, ...CATALOG_HOME })
    render(<App />)

    const banner = screen.getByRole('banner')
    expect(within(banner).getByRole('link', { name: 'Electronics Store home' })).toHaveAttribute('href', '#/')
    expect(screen.getByRole('main')).toContainElement(screen.getByRole('heading', { level: 1 }))
    expect(screen.getByRole('contentinfo')).toBeInTheDocument()
    expect(await within(banner).findByRole('link', { name: 'Sign in' })).toHaveAttribute('href', '#/login')
  })

  it('has a skip link that moves focus to the main content without changing the route', () => {
    mockApi({ ...SIGNED_OUT, ...CATALOG_HOME })
    render(<App />)

    fireEvent.click(screen.getByRole('link', { name: 'Skip to main content' }))

    expect(screen.getByRole('main')).toHaveFocus()
    expect(window.location.hash).toBe('')
  })

  it('greets a signed-in user using the server profile', async () => {
    mockApi({ ...CATALOG_HOME, 'GET /api/accounts/profile': () => json(200, PROFILE) })
    render(<App />)

    const banner = screen.getByRole('banner')
    expect(await within(banner).findByRole('link', { name: /Hi, Jane/ })).toHaveAttribute('href', '#/account')
    expect(within(banner).getByRole('button', { name: 'Sign out' })).toBeInTheDocument()
  })

  it('shows account pages inside the legacy wrapper', async () => {
    mockApi({ ...SIGNED_OUT, ...CATALOG_HOME })
    render(<App />)

    await goTo('#/register')

    const heading = screen.getByRole('heading', { name: 'Create an account' })
    expect(heading.closest('.legacy-page')).not.toBeNull()
  })

  it('shows a coming-soon page for storefront routes that are not built yet', async () => {
    mockApi({ ...SIGNED_OUT, ...CATALOG_HOME })
    render(<App />)

    await goTo('#/orders')

    expect(screen.getByRole('heading', { name: 'This page is on its way' })).toBeInTheDocument()
  })

  it('shows the admin link only to administrators', async () => {
    mockApi({ ...CATALOG_HOME, 'GET /api/accounts/profile': () => json(200, { ...PROFILE, roles: ['ADMIN', 'CUSTOMER'] }) })
    render(<App />)

    const banner = screen.getByRole('banner')
    expect(await within(banner).findByRole('link', { name: 'Admin' })).toHaveAttribute('href', '#/admin/catalog')
  })
})
