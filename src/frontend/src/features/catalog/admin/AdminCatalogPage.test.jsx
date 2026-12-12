import { fireEvent, render, screen, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { clearCsrfToken } from '../../../api/httpClient.js'
import App from '../../../App.jsx'
import { BRANDS, CATALOG_NAV, PRODUCT_TYPES } from '../../../test/catalogFixtures.js'
import { CSRF, json, mockApi, PROFILE, SIGNED_OUT } from '../../../test/mockApi.js'

const ADMIN = { ...PROFILE, roles: ['ADMIN', 'CUSTOMER'] }

const FORM_DATA = {
  'GET /api/catalog/product-types': () => json(200, PRODUCT_TYPES),
  'GET /api/catalog/admin/brands?pageSize=50': () => json(200, { ...BRANDS, pageSize: 50 }),
  'GET /api/catalog/admin/categories': () =>
    json(200, [
      { categoryId: 'c-laptops', parentCategoryId: null, name: 'Laptops', slug: 'laptops', status: 'ACTIVE', displayOrder: 0, productCount: 0 },
    ]),
}

const ADMIN_PRODUCT = {
  productId: 'p-new',
  productTypeCode: 'GENERIC',
  brandId: null,
  brandName: null,
  name: 'Gadget',
  slug: 'gadget',
  description: null,
  modelName: null,
  modelNumber: null,
  specifications: {},
  status: 'DRAFT',
  publishedAt: null,
  categoryIds: [],
  variants: [
    {
      variantId: 'v-1',
      sku: 'GDG-1',
      displayName: 'Standard',
      optionValues: {},
      price: 10,
      currency: 'USD',
      maxPerCheckoutQuantity: 5,
      status: 'DRAFT',
    },
  ],
  media: [],
  updatedAt: '2026-12-01T00:00:00Z',
}

describe('Catalog administration', () => {
  beforeEach(() => {
    clearCsrfToken()
    window.location.hash = ''
  })

  afterEach(() => vi.restoreAllMocks())

  it('is not available to customers or signed-out visitors', async () => {
    mockApi({ ...CATALOG_NAV, 'GET /api/accounts/profile': () => json(200, PROFILE) })
    window.location.hash = '#/admin/catalog'
    const { unmount } = render(<App />)
    expect(await screen.findByRole('heading', { name: 'Not available' })).toBeInTheDocument()
    unmount()

    mockApi({ ...SIGNED_OUT, ...CATALOG_NAV })
    render(<App />)
    expect(await screen.findByRole('heading', { name: 'Sign in required' })).toBeInTheDocument()
  })

  it('lists products of every status for administrators', async () => {
    mockApi({
      ...CATALOG_NAV,
      'GET /api/accounts/profile': () => json(200, ADMIN),
      'GET /api/catalog/admin/products?pageSize=25': () =>
        json(200, {
          items: [
            { productId: 'p-1', slug: 'a', name: 'Draft thing', status: 'DRAFT', productTypeCode: 'GENERIC', brandName: null, variantCount: 1, activeVariantCount: 0 },
          ],
          page: 1,
          pageSize: 25,
          totalCount: 1,
        }),
    })
    window.location.hash = '#/admin/catalog'
    render(<App />)

    const row = (await screen.findByRole('link', { name: 'Draft thing' })).closest('tr')
    expect(row).toHaveTextContent('DRAFT')
    expect(row).toHaveTextContent('0 / 1')
    expect(screen.getByRole('link', { name: 'Draft thing' })).toHaveAttribute('href', '#/admin/catalog?product=p-1')
  })

  it('generates specification inputs from the product type and shows server validation next to them', async () => {
    const calls = mockApi({
      ...CSRF,
      ...CATALOG_NAV,
      ...FORM_DATA,
      'GET /api/accounts/profile': () => json(200, ADMIN),
      'POST /api/catalog/admin/products': () =>
        json(400, {
          title: 'One or more validation errors occurred.',
          code: 'specifications_out_of_range',
          errors: { specifications: ['Screen size must be between 10 and 20.'] },
        }),
    })
    window.location.hash = '#/admin/catalog?product=new'
    render(<App />)

    const form = await screen.findByRole('form', { name: 'Create draft' })
    fireEvent.change(within(form).getByRole('combobox', { name: 'Product type *' }), { target: { value: 'LAPTOP' } })
    fireEvent.change(within(form).getByRole('textbox', { name: 'Name *' }), { target: { value: 'Aero' } })
    fireEvent.change(within(form).getByRole('textbox', { name: 'Processor *' }), { target: { value: '8-core' } })
    fireEvent.change(within(form).getByRole('textbox', { name: 'Screen size (in) *' }), { target: { value: '99' } })
    fireEvent.click(within(form).getByRole('checkbox', { name: 'Laptops' }))
    fireEvent.submit(form)

    expect(await screen.findByText('Screen size must be between 10 and 20.')).toBeInTheDocument()
    expect(screen.getByRole('alert')).toHaveTextContent('Please correct the highlighted fields.')
    const post = calls.find((c) => c.key === 'POST /api/catalog/admin/products')
    expect(JSON.parse(post.init.body)).toMatchObject({
      productTypeCode: 'LAPTOP',
      name: 'Aero',
      specifications: { cpu: '8-core', screen_size_in: 99 },
      categoryIds: ['c-laptops'],
    })
    expect(post.init.headers['X-CSRF-TOKEN']).toBe('csrf-1')
  })

  it('confirms before publishing and explains why a product cannot be published yet', async () => {
    vi.spyOn(window, 'confirm').mockReturnValue(true)
    mockApi({
      ...CSRF,
      ...CATALOG_NAV,
      ...FORM_DATA,
      'GET /api/accounts/profile': () => json(200, ADMIN),
      'GET /api/catalog/admin/products/p-new': () => json(200, ADMIN_PRODUCT),
      'POST /api/catalog/admin/products/p-new/publish': () =>
        json(409, { code: 'product_requires_active_variant', detail: 'Activate at least one variant before publishing.' }),
    })
    window.location.hash = '#/admin/catalog?product=p-new'
    render(<App />)

    const status = await screen.findByRole('region', { name: 'Status: DRAFT' })
    fireEvent.click(within(status).getByRole('button', { name: 'Publish' }))

    expect(window.confirm).toHaveBeenCalled()
    expect(await within(status).findByRole('alert')).toHaveTextContent('Activate at least one variant before publishing.')
    expect(screen.getByRole('button', { name: 'Activate GDG-1' })).toBeInTheDocument()
  })
})
