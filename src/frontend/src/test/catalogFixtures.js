// Catalog API responses for frontend tests (shapes mirror /api/catalog contracts).
import { json } from './mockApi.js'

export const CATEGORIES = [
  {
    categoryId: 'c-audio',
    name: 'Audio',
    slug: 'audio',
    description: null,
    productCount: 2,
    children: [{ categoryId: 'c-headphones', name: 'Headphones', slug: 'headphones', description: null, productCount: 1, children: [] }],
  },
  { categoryId: 'c-laptops', name: 'Laptops', slug: 'laptops', description: null, productCount: 1, children: [] },
]

export const BRANDS = {
  items: [
    { brandId: 'b-kestrel', name: 'Kestrel Audio', slug: 'kestrel-audio', status: 'ACTIVE' },
    { brandId: 'b-voltix', name: 'Voltix', slug: 'voltix', status: 'ACTIVE' },
  ],
  page: 1,
  pageSize: 8,
  totalCount: 2,
}

export function summary(overrides = {}) {
  return {
    productId: 'p-1',
    slug: 'studio-anc',
    name: 'Studio ANC Headphones',
    brand: { brandId: 'b-kestrel', name: 'Kestrel Audio', slug: 'kestrel-audio' },
    productTypeCode: 'HEADPHONES',
    minPrice: 249.99,
    maxPrice: 249.99,
    currency: 'USD',
    variantCount: 1,
    image: { url: 'https://images.unsplash.com/photo-1505740420928-5e560c06d30e', altText: 'Headphones' },
    availability: 'UNKNOWN',
    publishedAt: '2026-12-01T00:00:00Z',
    ...overrides,
  }
}

export function page(items, extra = {}) {
  return {
    items,
    page: 1,
    pageSize: 20,
    totalCount: items.length,
    sort: 'newest',
    category: null,
    categoryPath: [],
    subcategories: [],
    brand: null,
    ...extra,
  }
}

export const PRODUCT_TYPES = [
  {
    code: 'LAPTOP',
    displayName: 'Laptop',
    specifications: [
      { key: 'cpu', label: 'Processor', kind: 'text', required: true, unit: null, min: null, max: null, allowedValues: null, filterable: false },
      { key: 'screen_size_in', label: 'Screen size', kind: 'number', required: true, unit: 'in', min: 10, max: 20, allowedValues: null, filterable: true },
      { key: 'os', label: 'Operating system', kind: 'choice', required: false, unit: null, min: null, max: null, allowedValues: ['windows', 'macos'], filterable: true },
    ],
    options: [
      { key: 'ram_gb', label: 'Memory', kind: 'integer', required: false, unit: 'GB', min: 4, max: 256, allowedValues: null, filterable: true },
      { key: 'color', label: 'Color', kind: 'text', required: false, unit: null, min: null, max: null, allowedValues: null, filterable: true },
    ],
  },
  { code: 'GENERIC', displayName: 'Other', specifications: [], options: [] },
]

function variant(overrides) {
  return {
    variantId: 'v-1',
    sku: 'VX-16-SLV',
    displayName: '16 GB / Silver',
    optionValues: { ram_gb: 16, color: 'Silver' },
    price: 1249,
    currency: 'USD',
    maxPerCheckoutQuantity: 5,
    status: 'ACTIVE',
    isPurchasable: true,
    availability: { status: 'UNKNOWN', availableQuantity: null },
    images: [],
    ...overrides,
  }
}

export const LAPTOP_DETAIL = {
  productId: 'p-laptop',
  slug: 'aero-14',
  name: 'Aero 14 Laptop',
  description: 'A light laptop.',
  modelName: 'Aero 14',
  modelNumber: 'VX-A14',
  brand: { brandId: 'b-voltix', name: 'Voltix', slug: 'voltix' },
  productTypeCode: 'LAPTOP',
  productTypeName: 'Laptop',
  specifications: { cpu: '8-core', screen_size_in: 14, os: 'windows' },
  specificationLabels: PRODUCT_TYPES[0].specifications,
  optionLabels: PRODUCT_TYPES[0].options,
  categories: [{ categoryId: 'c-laptops', name: 'Laptops', slug: 'laptops' }],
  breadcrumb: [],
  variants: [
    variant({}),
    variant({
      variantId: 'v-2',
      sku: 'VX-32-GRP',
      displayName: '32 GB / Graphite',
      optionValues: { ram_gb: 32, color: 'Graphite' },
      price: 1549,
      availability: { status: 'OUT_OF_STOCK', availableQuantity: 0 },
      images: [{ mediaId: 'm-2', variantId: 'v-2', url: 'https://images.unsplash.com/photo-graphite', altText: 'Graphite laptop', isPrimary: true, displayOrder: 0 }],
    }),
  ],
  images: [{ mediaId: 'm-1', variantId: null, url: 'https://images.unsplash.com/photo-shared', altText: 'Laptop', isPrimary: true, displayOrder: 0 }],
  publishedAt: '2026-12-01T00:00:00Z',
}

/** Routes the shell needs on every page (header/footer categories). */
export const CATALOG_NAV = {
  'GET /api/catalog/categories': () => json(200, CATEGORIES),
}

/** Routes for the home page sections. */
export const CATALOG_HOME = {
  ...CATALOG_NAV,
  'GET /api/catalog/products?sort=newest&pageSize=8': () =>
    json(200, page([summary(), summary({ productId: 'p-2', slug: 'aero-14', name: 'Aero 14 Laptop', variantCount: 2, minPrice: 1249, maxPrice: 1549 })])),
  'GET /api/catalog/products?maxPrice=100&sort=price_asc&pageSize=10': () =>
    json(200, page([summary({ productId: 'p-3', slug: 'glide-mouse', name: 'Glide Mouse', minPrice: 34.99, maxPrice: 34.99, availability: 'OUT_OF_STOCK' })])),
  'GET /api/catalog/brands?pageSize=8': () => json(200, BRANDS),
}
