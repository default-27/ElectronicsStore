import { fireEvent, render, screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it } from 'vitest'
import { clearCsrfToken } from '../../api/httpClient.js'
import App from '../../App.jsx'
import { CATALOG_HOME, CATEGORIES } from '../../test/catalogFixtures.js'
import { json, mockApi, SIGNED_OUT } from '../../test/mockApi.js'

describe('HomePage', () => {
  beforeEach(() => {
    clearCsrfToken()
    window.location.hash = ''
  })

  it('presents the storefront sections from catalog data', async () => {
    mockApi({ ...SIGNED_OUT, ...CATALOG_HOME })
    render(<App />)

    for (const name of ['Shop by category', 'New arrivals', 'Under $100', 'Shop by brand']) {
      expect(await screen.findByRole('heading', { level: 2, name })).toBeInTheDocument()
    }
    const categories = screen.getByRole('region', { name: 'Shop by category' })
    expect(await within(categories).findByRole('link', { name: /Audio/ })).toHaveAttribute('href', '#/category/audio')
    expect(within(categories).getAllByRole('link').length).toBe(CATEGORIES.length + 1)
    expect(within(screen.getByRole('region', { name: 'Shop by brand' })).getByRole('link', { name: 'Voltix' })).toHaveAttribute('href', '#/brand/voltix')
  })

  it('shows USD prices without ratings, and no stock claim while availability is unknown', async () => {
    mockApi({ ...SIGNED_OUT, ...CATALOG_HOME })
    render(<App />)

    const arrivals = await screen.findByRole('region', { name: 'New arrivals' })
    const [single, multi] = await within(arrivals).findAllByRole('article')
    expect(within(single).getByRole('link', { name: 'Studio ANC Headphones' })).toHaveAttribute('href', '#/product/studio-anc')
    expect(within(single).getByText('$249.99')).toBeInTheDocument()
    expect(within(single).queryByText(/In stock|out of 5/)).not.toBeInTheDocument()
    expect(within(multi).getByText('From $1,249.00')).toBeInTheDocument()
    expect(within(multi).getByRole('link', { name: /Choose options/ })).toHaveAttribute('href', '#/product/aero-14')
    expect(screen.queryByRole('heading', { name: /Top rated/ })).not.toBeInTheDocument()
  })

  it('does not advertise out-of-scope features', async () => {
    mockApi({ ...SIGNED_OUT, ...CATALOG_HOME })
    render(<App />)
    await screen.findByRole('heading', { name: 'New arrivals' })

    const text = document.body.textContent.toLowerCase()
    for (const phrase of ['wishlist', 'cash on delivery', 'free delivery', 'free shipping', 'track your order', 'returns', 'pre-order']) {
      expect(text).not.toContain(phrase)
    }
  })

  it('adds a single-variant product to the demo cart and announces it', async () => {
    mockApi({ ...SIGNED_OUT, ...CATALOG_HOME })
    render(<App />)

    const arrivals = await screen.findByRole('region', { name: 'New arrivals' })
    fireEvent.click(await within(arrivals).findByRole('button', { name: /^Add to cart/ }))

    expect(screen.getByRole('link', { name: 'Cart, 1 item' })).toBeInTheDocument()
    expect(await screen.findByText('Studio ANC Headphones added to your cart (demo).')).toBeInTheDocument()
  })

  it('disables buying out-of-stock products', async () => {
    mockApi({ ...SIGNED_OUT, ...CATALOG_HOME })
    render(<App />)

    const rail = await screen.findByRole('region', { name: 'Under $100' })
    expect(await within(rail).findByRole('button', { name: /Out of stock/ })).toBeDisabled()
  })

  it('hides product sections when the catalog is empty and reports load failures', async () => {
    mockApi({
      ...SIGNED_OUT,
      'GET /api/catalog/categories': () => json(503, { title: 'Unavailable' }),
      'GET /api/catalog/products?sort=newest&pageSize=8': () => json(200, { items: [], page: 1, pageSize: 8, totalCount: 0 }),
      'GET /api/catalog/products?maxPrice=100&sort=price_asc&pageSize=10': () => json(200, { items: [], page: 1, pageSize: 10, totalCount: 0 }),
      'GET /api/catalog/brands?pageSize=8': () => json(200, { items: [], page: 1, pageSize: 8, totalCount: 0 }),
    })
    render(<App />)

    const categories = screen.getByRole('region', { name: 'Shop by category' })
    expect(await within(categories).findByRole('alert')).toHaveTextContent('Something went wrong')
    expect(screen.queryByRole('heading', { name: 'New arrivals' })).not.toBeInTheDocument()
    expect(screen.queryByRole('heading', { name: 'Shop by brand' })).not.toBeInTheDocument()
  })

  it('searches from the header', () => {
    mockApi({ ...SIGNED_OUT, ...CATALOG_HOME })
    render(<App />)

    const [search] = screen.getAllByRole('searchbox', { name: 'Search products' })
    fireEvent.change(search, { target: { value: 'laptop' } })
    fireEvent.submit(search.closest('form'))

    expect(window.location.hash).toBe('#/search?q=laptop')
  })

  it('opens and closes the category menu with the keyboard', async () => {
    mockApi({ ...SIGNED_OUT, ...CATALOG_HOME })
    render(<App />)
    await screen.findAllByRole('link', { name: 'Laptops' })

    fireEvent.click(screen.getByRole('button', { name: 'Open categories menu' }))
    const dialog = screen.getByRole('dialog', { name: 'Shop by category' })
    expect(within(dialog).getAllByRole('link').length).toBeGreaterThanOrEqual(CATEGORIES.length)
    expect(within(dialog).getByRole('button', { name: 'Close menu' })).toHaveFocus()

    fireEvent.keyDown(document, { key: 'Escape' })
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
  })
})
