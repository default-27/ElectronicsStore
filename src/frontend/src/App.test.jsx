import { render, screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import App from './App.jsx'

describe('App shell', () => {
  it('renders the layout landmarks without feature content', () => {
    render(<App />)

    expect(screen.getByRole('banner')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Electronics Store' })).toHaveAttribute('href', '/')
    expect(screen.getByRole('main')).toBeEmptyDOMElement()
    expect(screen.getByRole('contentinfo')).toBeInTheDocument()
  })

  it('offers a skip link to the main content', () => {
    render(<App />)

    expect(screen.getByRole('link', { name: 'Skip to main content' })).toHaveAttribute('href', '#main-content')
  })
})
