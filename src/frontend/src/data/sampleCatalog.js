// SAMPLE DATA FOR FRONTEND DEVELOPMENT ONLY.
// Brands, products, prices, ratings and stock below are fictional and exist only to build and test pages
// before the Catalog, Inventory, Reviews and Promotions APIs exist. Nothing here is persisted or sent to
// the backend. Replace with API data when those phases land.
//
// Photos are hotlinked from the Unsplash CDN (images.unsplash.com), as the Unsplash guidelines require,
// and credited in the footer. Product names/brands are invented and are not tied to any brand in a photo.

const UNSPLASH_CDN = 'https://images.unsplash.com'

/** Builds a sized Unsplash CDN URL; `w`/`h` in CSS pixels. */
export function unsplashUrl(photoId, { w, h, fit = 'crop' } = {}) {
  const params = new URLSearchParams({ auto: 'format', fit, q: '70' })
  if (w) params.set('w', String(w))
  if (h) params.set('h', String(h))
  return `${UNSPLASH_CDN}/photo-${photoId}?${params}`
}

/** `srcSet` for responsive images at 1x/2x of the given widths (square when `square`). */
export function unsplashSrcSet(photoId, widths, { square = false } = {}) {
  return widths.map((w) => `${unsplashUrl(photoId, { w, h: square ? w : undefined })} ${w}w`).join(', ')
}

export const PHOTOS = {
  laptopDesk: '1496181133206-80ce9b88a853',
  laptopGlow: '1517336714731-489689fd1ca8',
  smartphone: '1511707171634-5f897ff02aa9',
  headphonesYellow: '1505740420928-5e560c06d30e',
  headphonesBlack: '1585298723682-7115561c51b7',
  headphonesGrey: '1583394838336-acd977736f90',
  headphonesRetro: '1484704849700-f032a568e944',
  watchWhite: '1523275335684-37898b6baf30',
  watchBlack: '1546868871-7041f2a55e12',
  tvLiving: '1593359677879-a4bb92f829d1',
  gamingSetup: '1542751371-adc38448a05e',
  console: '1606813907291-d86efa9b94db',
  cameraFlatlay: '1516035069371-29a1b244cc32',
  speakerBookshelf: '1545454675-3531b543be5d',
  speakerPortable: '1608043152269-423dbba4e7e1',
  tabletPencil: '1544244015-0df4b3ffc6b0',
  mouse: '1527864550417-7fd91fc51a46',
  keyboard: '1587829741301-dc798b83add3',
  monitor: '1527443224154-c4a3942d3acf',
  deskAccessories: '1498049794561-7780e7231661',
  earbuds: '1600294037681-c80b4cb5b434',
  teamLaptops: '1519389950473-47ba0277781c',
}

export const CATEGORIES = [
  { slug: 'laptops', name: 'Laptops', photo: PHOTOS.laptopGlow, productCount: 42 },
  { slug: 'phones', name: 'Phones', photo: PHOTOS.smartphone, productCount: 36 },
  { slug: 'audio', name: 'Audio', photo: PHOTOS.headphonesYellow, productCount: 58 },
  { slug: 'wearables', name: 'Wearables', photo: PHOTOS.watchWhite, productCount: 21 },
  { slug: 'tvs', name: 'TVs', photo: PHOTOS.tvLiving, productCount: 18 },
  { slug: 'gaming', name: 'Gaming', photo: PHOTOS.console, productCount: 27 },
  { slug: 'cameras', name: 'Cameras', photo: PHOTOS.cameraFlatlay, productCount: 15 },
  { slug: 'tablets', name: 'Tablets', photo: PHOTOS.tabletPencil, productCount: 12 },
  { slug: 'accessories', name: 'Accessories', photo: PHOTOS.deskAccessories, productCount: 64 },
]

export const BRANDS = [
  { slug: 'voltix', name: 'Voltix' },
  { slug: 'northwave', name: 'Northwave' },
  { slug: 'lumora', name: 'Lumora' },
  { slug: 'kestrel-audio', name: 'Kestrel Audio' },
  { slug: 'orbitron', name: 'Orbitron' },
  { slug: 'pixelforge', name: 'Pixelforge' },
  { slug: 'arcline', name: 'Arcline' },
  { slug: 'tidal-labs', name: 'Tidal Labs' },
]

/**
 * `stock` mimics Inventory availability: 0 = out of stock (back-in-stock email alert),
 * 1–5 = low stock, otherwise in stock. `variants` mimics Catalog variant options.
 */
export const PRODUCTS = [
  {
    slug: 'voltix-aero-14-laptop',
    name: 'Aero 14 Laptop, 16 GB RAM, 512 GB SSD',
    brand: 'Voltix',
    category: 'laptops',
    price: 1249,
    rating: 4.6,
    reviewCount: 214,
    stock: 18,
    variants: '2 colors',
    photo: PHOTOS.laptopDesk,
    isNew: false,
  },
  {
    slug: 'northwave-nova-x-smartphone',
    name: 'Nova X Smartphone, 256 GB, 6.5" OLED',
    brand: 'Northwave',
    category: 'phones',
    price: 799,
    rating: 4.4,
    reviewCount: 389,
    stock: 4,
    variants: '3 colors · 2 sizes',
    photo: PHOTOS.smartphone,
    isNew: true,
  },
  {
    slug: 'kestrel-audio-studio-anc-headphones',
    name: 'Studio ANC Wireless Over-Ear Headphones',
    brand: 'Kestrel Audio',
    category: 'audio',
    price: 249.99,
    rating: 4.8,
    reviewCount: 1032,
    stock: 40,
    variants: '2 colors',
    photo: PHOTOS.headphonesBlack,
    isNew: false,
  },
  {
    slug: 'lumora-pulse-2-smartwatch',
    name: 'Pulse 2 Smartwatch with Heart-Rate and GPS',
    brand: 'Lumora',
    category: 'wearables',
    price: 329,
    rating: 4.3,
    reviewCount: 156,
    stock: 0,
    variants: '2 sizes',
    photo: PHOTOS.watchBlack,
    isNew: true,
  },
  {
    slug: 'orbitron-boom-portable-speaker',
    name: 'Boom Go Portable Bluetooth Speaker, Waterproof',
    brand: 'Orbitron',
    category: 'audio',
    price: 129.5,
    rating: 4.5,
    reviewCount: 642,
    stock: 25,
    variants: '4 colors',
    photo: PHOTOS.speakerBookshelf,
    isNew: false,
  },
  {
    slug: 'pixelforge-slate-11-tablet',
    name: 'Slate 11 Tablet, 128 GB, Wi-Fi, with Stylus',
    brand: 'Pixelforge',
    category: 'tablets',
    price: 549,
    rating: 4.2,
    reviewCount: 98,
    stock: 9,
    variants: '2 storage sizes',
    photo: PHOTOS.tabletPencil,
    isNew: false,
  },
  {
    slug: 'arcline-glide-wireless-mouse',
    name: 'Glide Wireless Mouse, Silent Clicks',
    brand: 'Arcline',
    category: 'accessories',
    price: 34.99,
    rating: 4.1,
    reviewCount: 507,
    stock: 120,
    variants: null,
    photo: PHOTOS.mouse,
    isNew: false,
  },
  {
    slug: 'arcline-flat-keys-keyboard',
    name: 'Flat Keys Slim Wireless Keyboard',
    brand: 'Arcline',
    category: 'accessories',
    price: 79,
    rating: 4.4,
    reviewCount: 233,
    stock: 3,
    variants: '2 layouts',
    photo: PHOTOS.keyboard,
    isNew: true,
  },
  {
    slug: 'tidal-labs-view-27-all-in-one',
    name: 'View 27" All-in-One Desktop, 5K Display',
    brand: 'Tidal Labs',
    category: 'laptops',
    price: 1899,
    rating: 4.7,
    reviewCount: 61,
    stock: 6,
    variants: null,
    photo: PHOTOS.monitor,
    isNew: true,
  },
  {
    slug: 'kestrel-audio-buds-pro',
    name: 'Buds Pro True Wireless Earbuds with Charging Case',
    brand: 'Kestrel Audio',
    category: 'audio',
    price: 159,
    rating: 4.5,
    reviewCount: 871,
    stock: 0,
    variants: null,
    photo: PHOTOS.earbuds,
    isNew: true,
  },
  {
    slug: 'kestrel-audio-classic-wired',
    name: 'Classic Wired On-Ear Headphones',
    brand: 'Kestrel Audio',
    category: 'audio',
    price: 59,
    rating: 4.0,
    reviewCount: 145,
    stock: 32,
    variants: null,
    photo: PHOTOS.headphonesGrey,
    isNew: false,
  },
  {
    slug: 'lumora-band-lite',
    name: 'Band Lite Fitness Watch, Sleep Tracking',
    brand: 'Lumora',
    category: 'wearables',
    price: 89,
    rating: 4.2,
    reviewCount: 302,
    stock: 15,
    variants: '3 colors',
    photo: PHOTOS.watchWhite,
    isNew: true,
  },
]

/** Curated home collections (Catalog will own these via categories/filters). */
export const FEATURED_PRODUCT_SLUGS = [
  'voltix-aero-14-laptop',
  'northwave-nova-x-smartphone',
  'kestrel-audio-studio-anc-headphones',
  'lumora-pulse-2-smartwatch',
  'orbitron-boom-portable-speaker',
  'pixelforge-slate-11-tablet',
  'arcline-glide-wireless-mouse',
  'tidal-labs-view-27-all-in-one',
  'kestrel-audio-classic-wired',
  'arcline-flat-keys-keyboard',
]

export const SAMPLE_COUPON = { code: 'WELCOME10', percentOff: 10, minimumOrder: 100 }

export function productBySlug(slug) {
  return PRODUCTS.find((product) => product.slug === slug)
}

export function newArrivals() {
  return PRODUCTS.filter((product) => product.isNew)
}

export function topRated(limit = 5) {
  return [...PRODUCTS].sort((a, b) => b.rating - a.rating || b.reviewCount - a.reviewCount).slice(0, limit)
}
