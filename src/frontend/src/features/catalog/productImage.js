// Product images come from Catalog media URLs. Unsplash CDN URLs accept sizing parameters; any other
// storage URL is used as-is.
const UNSPLASH_HOST = 'images.unsplash.com'

function isUnsplash(url) {
  try {
    return new URL(url).hostname === UNSPLASH_HOST
  } catch {
    return false
  }
}

/** Sized URL for display (`w`/`h` in CSS pixels). */
export function sizedImageUrl(url, { w, h } = {}) {
  if (!url || !isUnsplash(url)) {
    return url
  }
  const sized = new URL(url)
  sized.searchParams.set('auto', 'format')
  sized.searchParams.set('fit', 'crop')
  sized.searchParams.set('q', '70')
  if (w) sized.searchParams.set('w', String(w))
  if (h) sized.searchParams.set('h', String(h))
  return sized.toString()
}

/** `srcSet` for widths (square crops when `square`), or undefined when the URL cannot be resized. */
export function imageSrcSet(url, widths, { square = false } = {}) {
  if (!url || !isUnsplash(url)) {
    return undefined
  }
  return widths.map((w) => `${sizedImageUrl(url, { w, h: square ? w : undefined })} ${w}w`).join(', ')
}
