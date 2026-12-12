import { act, fireEvent, render, screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it } from 'vitest'
import { clearCsrfToken } from '../../api/httpClient.js'
import App from '../../App.jsx'
import { BRANDS, CATALOG_NAV, LAPTOP_DETAIL, page, PRODUCT_TYPES, summary } from '../../test/catalogFixtures.js'
import { json, mockApi, SIGNED_OUT } from '../../test/mockApi.js'

const LISTING_SUPPORT = {
  ...SIGNED_OUT,
  ...CATALOG_NAV,
  'GET /api/catalog/product-types': () => json(200, PRODUCT_TYPES),
  'GET /api/catalog/brands?pageSize=50': () => json(200, BRANDS),
}

async function open(hash) {
  window.location.hash = hash
  render(<App />)
}

async function goTo(hash) {
  await act(async () => {
    window.location.hash = hash
    window.dispatchEvent(new HashChangeEvent('hashchange'))
  })
}

describe('Product listing', () => {
  beforeEach(() => {
    clearCsrfToken()
    window.location.hash = ''
  })

  it('lists a category with its breadcrumb, subcategories and product links that keep the category', async () => {
    mockApi({
      ...LISTING_SUPPORT,
      'GET /api/catalog/products?sort=price_asc&category=audio': () =>
        json(200, page([summary()], {
          sort: 'price_asc',
          category: { categoryId: 'c-audio', name: 'Audio', slug: 'audio' },
          categoryPath: [{ categoryId: 'c-audio', name: 'Audio', slug: 'audio' }],
          subcategories: [{ categoryId: 'c-headphones', name: 'Headphones', slug: 'headphones' }],
        })),
    })
    await open('#/category/audio?sort=price_asc')

    expect(await screen.findByRole('heading', { level: 1, name: 'Audio' })).toBeInTheDocument()
    expect(screen.getByText('1 product')).toBeInTheDocument()
    expect(within(screen.getByRole('navigation', { name: 'Subcategories' })).getByRole('link', { name: 'Headphones' })).toHaveAttribute('href', '#/category/headphones')
    expect(screen.getByRole('link', { name: 'Studio ANC Headphones' })).toHaveAttribute('href', '#/product/studio-anc?via=audio')
    expect(screen.getByRole('combobox', { name: 'Sort by' })).toHaveValue('price_asc')
  })

  it('builds the URL from filters, including attribute filters of the chosen product type', async () => {
    mockApi({ ...LISTING_SUPPORT, 'GET /api/catalog/products': () => json(200, page([summary()])) })
    await open('#/products')
    await screen.findByRole('link', { name: 'Studio ANC Headphones' })
    const filters = screen.getByRole('form', { name: 'Filters' })

    fireEvent.change(await within(filters).findByRole('combobox', { name: 'Product type' }), { target: { value: 'LAPTOP' } })
    fireEvent.change(within(filters).getByRole('combobox', { name: 'Operating system' }), { target: { value: 'windows' } })
    fireEvent.change(within(filters).getByRole('textbox', { name: 'Memory (GB)' }), { target: { value: '16' } })
    fireEvent.change(within(filters).getByRole('textbox', { name: 'Minimum price' }), { target: { value: '100' } })
    fireEvent.submit(filters)

    expect(window.location.hash).toBe('#/products?type=LAPTOP&minPrice=100&opt.ram_gb=16&spec.os=windows')
  })

  it('changes the sort through the URL and resets to the first page', async () => {
    mockApi({ ...LISTING_SUPPORT, 'GET /api/catalog/products?page=2': () => json(200, page([summary()], { page: 2 })) })
    await open('#/products?page=2')
    await screen.findByRole('link', { name: 'Studio ANC Headphones' })

    fireEvent.change(screen.getByRole('combobox', { name: 'Sort by' }), { target: { value: 'price_desc' } })

    expect(window.location.hash).toBe('#/products?sort=price_desc')
  })

  it('shows search results, pagination, and an empty state', async () => {
    mockApi({
      ...LISTING_SUPPORT,
      'GET /api/catalog/products?q=headphones': () => json(200, page([summary()], { totalCount: 45, sort: 'relevance' })),
      'GET /api/catalog/products?q=zzz': () => json(200, page([], { sort: 'relevance' })),
    })
    await open('#/search?q=headphones')

    expect(await screen.findByRole('heading', { level: 1, name: 'Search results for “headphones”' })).toBeInTheDocument()
    const pagination = screen.getByRole('navigation', { name: 'Pagination' })
    expect(within(pagination).getByText('Page 1 of 3')).toBeInTheDocument()
    expect(within(pagination).getByRole('link', { name: 'Next page' })).toHaveAttribute('href', '#/search?q=headphones&page=2')

    await goTo('#/search?q=zzz')
    expect(await screen.findByRole('heading', { name: 'No products match' })).toBeInTheDocument()
  })

  it('reports unknown categories and failed loads', async () => {
    mockApi({
      ...LISTING_SUPPORT,
      'GET /api/catalog/products?category=nope': () => json(404, { code: 'category_not_found', title: 'Not found' }),
      'GET /api/catalog/products': () => json(500, { title: 'Server error' }),
    })
    await open('#/category/nope')
    expect(await screen.findByRole('heading', { name: 'Category not found' })).toBeInTheDocument()

    await goTo('#/products')
    expect(await screen.findByRole('alert')).toHaveTextContent('Something went wrong on our side')
    expect(screen.getByRole('button', { name: 'Try again' })).toBeInTheDocument()
  })
})

describe('Product page', () => {
  beforeEach(() => {
    clearCsrfToken()
    window.location.hash = ''
  })

  it('selects variants by option, updating SKU, price, gallery and purchase state', async () => {
    mockApi({ ...SIGNED_OUT, ...CATALOG_NAV, 'GET /api/catalog/products/aero-14': () => json(200, LAPTOP_DETAIL) })
    await open('#/product/aero-14')

    expect(await screen.findByRole('heading', { level: 1, name: 'Aero 14 Laptop' })).toBeInTheDocument()
    expect(screen.getByText('VX-16-SLV')).toBeInTheDocument()
    expect(screen.getByText('$1,249.00')).toBeInTheDocument()
    expect(screen.getByText('Availability is confirmed at checkout.')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Add to cart' })).toBeEnabled()
    expect(screen.getByRole('img', { name: 'Laptop' })).toBeInTheDocument() // shared gallery

    fireEvent.click(screen.getByRole('button', { name: '32 GB' }))

    expect(screen.getByText('VX-32-GRP')).toBeInTheDocument()
    expect(screen.getByText('$1,549.00')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Graphite' })).toHaveAttribute('aria-pressed', 'true')
    expect(screen.getByRole('button', { name: 'Out of stock' })).toBeDisabled()
    expect(screen.getByRole('img', { name: 'Graphite laptop' })).toBeInTheDocument() // variant gallery wins
  })

  it('shows specifications with units and the breadcrumb of the category navigated through', async () => {
    mockApi({
      ...SIGNED_OUT,
      ...CATALOG_NAV,
      'GET /api/catalog/products/aero-14?via=laptops': () =>
        json(200, { ...LAPTOP_DETAIL, breadcrumb: [{ categoryId: 'c-laptops', name: 'Laptops', slug: 'laptops' }] }),
    })
    await open('#/product/aero-14?via=laptops')

    const specs = await screen.findByRole('table')
    expect(within(specs).getByRole('row', { name: 'Screen size 14 in' })).toBeInTheDocument()
    expect(within(specs).getByRole('row', { name: 'Operating system windows' })).toBeInTheDocument()
    const breadcrumb = screen.getByRole('navigation', { name: 'Breadcrumb' })
    expect(within(breadcrumb).getByRole('link', { name: 'Laptops' })).toHaveAttribute('href', '#/category/laptops')
  })

  it('shows a not-found page for unknown or unpublished products', async () => {
    mockApi({ ...SIGNED_OUT, ...CATALOG_NAV, 'GET /api/catalog/products/gone': () => json(404, { code: 'product_not_found' }) })
    await open('#/product/gone')

    expect(await screen.findByRole('heading', { name: 'Product not found' })).toBeInTheDocument()
  })
})
