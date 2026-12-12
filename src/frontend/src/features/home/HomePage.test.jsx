import { fireEvent, render, screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it } from 'vitest'
import { clearCsrfToken } from '../../api/httpClient.js'
import App from '../../App.jsx'
import { CATEGORIES, PRODUCTS } from '../../data/sampleCatalog.js'
import { availabilityOf, formatUsd } from '../../lib/format.js'
import { mockApi, SIGNED_OUT } from '../../test/mockApi.js'

describe('HomePage', () => {
  beforeEach(() => {
    clearCsrfToken()
    window.location.hash = ''
    mockApi(SIGNED_OUT)
  })

  it('presents the main storefront sections', () => {
    render(<App />)

    for (const name of ['Shop by category', 'Featured products', 'New arrivals', 'Top rated by customers', 'Shop by brand']) {
      expect(screen.getByRole('heading', { level: 2, name })).toBeInTheDocument()
    }
    const categories = screen.getByRole('region', { name: 'Shop by category' })
    expect(within(categories).getAllByRole('link').length).toBe(CATEGORIES.length + 1)
  })

  it('shows USD prices, ratings and availability on product cards', () => {
    render(<App />)

    const featured = screen.getByRole('region', { name: 'Featured products' })
    const first = within(featured).getAllByRole('article')[0]
    const product = PRODUCTS[0]
    expect(within(first).getByRole('link', { name: product.name })).toHaveAttribute('href', `#/product/${product.slug}`)
    expect(within(first).getByText(formatUsd(product.price))).toBeInTheDocument()
    expect(within(first).getByText(`Rated ${product.rating.toFixed(1)} out of 5 from ${product.reviewCount} reviews`)).toBeInTheDocument()
    expect(within(first).getByText(availabilityOf(product.stock).label)).toBeInTheDocument()
  })

  it('does not advertise out-of-scope features', () => {
    render(<App />)

    const text = document.body.textContent.toLowerCase()
    for (const phrase of ['wishlist', 'cash on delivery', 'free delivery', 'free shipping', 'track your order', 'returns', 'pre-order']) {
      expect(text).not.toContain(phrase)
    }
  })

  it('adds an in-stock product to the demo cart and announces it', async () => {
    render(<App />)

    const featured = screen.getByRole('region', { name: 'Featured products' })
    fireEvent.click(within(featured).getAllByRole('button', { name: /^Add to cart/ })[0])

    expect(screen.getByRole('link', { name: 'Cart, 1 item' })).toBeInTheDocument()
    expect(await screen.findByText(`${PRODUCTS[0].name} added to your cart (demo).`)).toBeInTheDocument()
  })

  it('offers a back-in-stock alert instead of add to cart for out-of-stock products', async () => {
    render(<App />)

    const outOfStock = PRODUCTS.find((p) => p.stock === 0)
    const button = screen.getAllByRole('button', { name: `Notify me when ${outOfStock.name} is back in stock` })[0]
    fireEvent.click(button)

    expect(await screen.findByText(`We'll email you when ${outOfStock.name} is back in stock (demo).`)).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Cart, 0 items' })).toBeInTheDocument()
  })

  it('searches from the header', () => {
    render(<App />)

    const [search] = screen.getAllByRole('searchbox', { name: 'Search products' })
    fireEvent.change(search, { target: { value: 'laptop' } })
    fireEvent.submit(search.closest('form'))

    expect(window.location.hash).toBe('#/search?q=laptop')
  })

  it('opens and closes the category menu with the keyboard', () => {
    render(<App />)

    fireEvent.click(screen.getByRole('button', { name: 'Open categories menu' }))
    const dialog = screen.getByRole('dialog', { name: 'Shop by category' })
    expect(within(dialog).getAllByRole('link').length).toBeGreaterThanOrEqual(CATEGORIES.length)
    expect(within(dialog).getByRole('button', { name: 'Close menu' })).toHaveFocus()

    fireEvent.keyDown(document, { key: 'Escape' })
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
  })
})
