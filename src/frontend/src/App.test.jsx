import { act, render, screen } from '@testing-library/react'
import { beforeEach, describe, expect, it } from 'vitest'
import { clearCsrfToken } from './api/httpClient.js'
import App from './App.jsx'
import { json, mockApi, PROFILE, SIGNED_OUT } from './test/mockApi.js'

describe('App shell', () => {
  beforeEach(() => {
    clearCsrfToken()
    window.location.hash = ''
  })

  it('renders the layout landmarks and an empty home page', async () => {
    mockApi(SIGNED_OUT)
    render(<App />)

    expect(screen.getByRole('banner')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Electronics Store' })).toHaveAttribute('href', '/')
    expect(screen.getByRole('main')).toBeEmptyDOMElement()
    expect(screen.getByRole('contentinfo')).toBeInTheDocument()
    expect(await screen.findByRole('link', { name: 'Sign in' })).toHaveAttribute('href', '#/login')
  })

  it('offers a skip link to the main content', () => {
    mockApi(SIGNED_OUT)
    render(<App />)

    expect(screen.getByRole('link', { name: 'Skip to main content' })).toHaveAttribute('href', '#main-content')
  })

  it('greets a signed-in user using the server profile', async () => {
    mockApi({ 'GET /api/accounts/profile': () => json(200, PROFILE) })
    render(<App />)

    expect(await screen.findByRole('link', { name: 'Hi, Jane' })).toHaveAttribute('href', '#/account')
    expect(screen.getByRole('button', { name: 'Sign out' })).toBeInTheDocument()
  })

  it('shows the page for the current hash route', async () => {
    mockApi(SIGNED_OUT)
    render(<App />)

    await act(async () => {
      window.location.hash = '#/register'
      window.dispatchEvent(new HashChangeEvent('hashchange'))
    })

    expect(screen.getByRole('heading', { name: 'Create an account' })).toBeInTheDocument()
  })
})
