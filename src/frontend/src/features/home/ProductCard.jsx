import { availabilityLabel, formatPriceRange } from '../../lib/format.js'
import { hrefTo } from '../../navigation.js'
import { useDemoCart } from '../cart/demoCartState.js'
import { imageSrcSet, sizedImageUrl } from '../catalog/productImage.js'

const AVAILABILITY_STYLES = {
  in: 'text-success',
  out: 'text-ink-muted',
}

/** Product image with a neutral placeholder when the product has no active image yet. */
export function ProductImage({ image, widths, sizes, w, h, className, loading = 'lazy', square = true }) {
  if (!image?.url) {
    return (
      <span aria-hidden="true" className={`grid size-full place-items-center text-sm text-ink-muted ${className ?? ''}`}>
        No image
      </span>
    )
  }
  return (
    <img
      src={sizedImageUrl(image.url, { w, h })}
      srcSet={widths ? imageSrcSet(image.url, widths, { square }) : undefined}
      sizes={sizes}
      alt={image.altText ?? ''}
      width={w}
      height={h}
      loading={loading}
      decoding="async"
      className={className}
    />
  )
}

/** Listing tile for a Catalog product summary (GET /api/catalog/products). */
export function ProductCard({ product, headingLevel = 3, via }) {
  const { addItem } = useDemoCart()
  const availability = availabilityLabel(product.availability)
  const Heading = `h${headingLevel}`
  const href = hrefTo(`/product/${encodeURIComponent(product.slug)}`, { via })
  const hasOptions = product.variantCount > 1

  return (
    <article className="product-tile group">
      <a href={href} className="media-frame block bg-surface-muted" tabIndex={-1} aria-hidden="true">
        <ProductImage
          image={product.image}
          w={400}
          h={400}
          widths={[240, 400, 640]}
          sizes="(min-width: 75rem) 18vw, (min-width: 62rem) 22vw, (min-width: 48rem) 30vw, 45vw"
          className="media-cover transition-transform duration-300 group-hover:scale-[1.03]"
        />
        <span className="media-badges">{availability.status === 'out' && <span className="badge">Out of stock</span>}</span>
      </a>

      <div className="flex flex-1 flex-col gap-1.5 px-1">
        {product.brand && <p className="product-meta">{product.brand.name}</p>}
        <Heading className="product-title">
          <a href={href} className="link-muted text-ink">
            {product.name}
          </a>
        </Heading>
        {hasOptions && <p className="text-xs text-ink-muted">{product.variantCount} options</p>}
        <div className="mt-auto flex flex-wrap items-baseline justify-between gap-x-2 pt-1">
          <p className="price">{formatPriceRange(product.minPrice, product.maxPrice)}</p>
          {availability.label && (
            <p className={`text-xs font-medium ${AVAILABILITY_STYLES[availability.status] ?? ''}`}>{availability.label}</p>
          )}
        </div>
      </div>

      {availability.status === 'out' ? (
        <button type="button" className="btn btn-outline btn-sm btn-block" disabled>
          Out of stock
          <span className="sr-only">: {product.name}</span>
        </button>
      ) : hasOptions ? (
        <a href={href} className="btn btn-outline btn-sm btn-block">
          Choose options
          <span className="sr-only">: {product.name}</span>
        </a>
      ) : (
        <button type="button" className="btn btn-primary btn-sm btn-block" onClick={() => addItem(product)}>
          Add to cart
          <span className="sr-only">: {product.name}</span>
        </button>
      )}
    </article>
  )
}
