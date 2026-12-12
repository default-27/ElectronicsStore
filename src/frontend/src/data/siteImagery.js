// SITE IMAGERY (hero, promo and category art) hotlinked from the Unsplash CDN (images.unsplash.com), as the
// Unsplash guidelines require, and credited in the footer. Product data comes from the Catalog API; product
// photos are Catalog media. Nothing here is product data.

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

/** Decorative art for category tiles, by category slug; categories without art show their initial. */
export const CATEGORY_PHOTOS = {
  laptops: PHOTOS.laptopGlow,
  phones: PHOTOS.smartphone,
  audio: PHOTOS.headphonesYellow,
  headphones: PHOTOS.headphonesBlack,
  speakers: PHOTOS.speakerBookshelf,
  wearables: PHOTOS.watchWhite,
  tvs: PHOTOS.tvLiving,
  monitors: PHOTOS.monitor,
  gaming: PHOTOS.console,
  cameras: PHOTOS.cameraFlatlay,
  tablets: PHOTOS.tabletPencil,
  accessories: PHOTOS.deskAccessories,
}

// SAMPLE promotion copy until Promotions (Phase 06) supplies real coupons.
export const SAMPLE_COUPON = { code: 'WELCOME10', percentOff: 10, minimumOrder: 100 }
