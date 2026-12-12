import { BellIcon, StarIcon } from '../../components/ui/Icons.jsx'
import { unsplashSrcSet, unsplashUrl } from '../../data/sampleCatalog.js'
import { availabilityOf, formatUsd } from '../../lib/format.js'
import { useDemoCart } from '../cart/demoCartState.js'

export function Rating({ value, count, id }) {
  return (
    <div className="flex items-center gap-1.5">
      <span className="sr-only">
        Rated {value.toFixed(1)} out of 5 from {count} reviews
      </span>
      <span className="flex" aria-hidden="true">
        {[0, 1, 2, 3, 4].map((i) => (
          <StarIcon key={i} id={`${id}-${i}`} size={14} fill={Math.max(0, Math.min(1, value - i))} />
        ))}
      </span>
      <span className="text-xs text-ink-muted" aria-hidden="true">
        {value.toFixed(1)} ({count.toLocaleString('en-US')})
      </span>
    </div>
  )
}

const AVAILABILITY_STYLES = {
  in: 'text-success',
  low: 'text-warning',
  out: 'text-ink-muted',
}

export function ProductCard({ product, headingLevel = 3 }) {
  const { addItem, requestStockAlert } = useDemoCart()
  const availability = availabilityOf(product.stock)
  const Heading = `h${headingLevel}`
  const href = `#/product/${product.slug}`

  return (
    <article className="product-tile group">
      <a href={href} className="media-frame block bg-surface-muted" tabIndex={-1} aria-hidden="true">
        <img
          src={unsplashUrl(product.photo, { w: 400, h: 400 })}
          srcSet={unsplashSrcSet(product.photo, [240, 400, 640], { square: true })}
          sizes="(min-width: 75rem) 18vw, (min-width: 62rem) 22vw, (min-width: 48rem) 30vw, 45vw"
          alt=""
          width="400"
          height="400"
          loading="lazy"
          decoding="async"
          className="media-cover transition-transform duration-300 group-hover:scale-[1.03]"
        />
        <span className="media-badges">
          {product.isNew && <span className="badge badge-new">New</span>}
          {availability.status === 'out' && <span className="badge">Out of stock</span>}
        </span>
      </a>

      <div className="flex flex-1 flex-col gap-1.5 px-1">
        <p className="product-meta">{product.brand}</p>
        <Heading className="product-title">
          <a href={href} className="link-muted text-ink">
            {product.name}
          </a>
        </Heading>
        <Rating value={product.rating} count={product.reviewCount} id={product.slug} />
        {product.variants && <p className="text-xs text-ink-muted">{product.variants}</p>}
        <div className="mt-auto flex flex-wrap items-baseline justify-between gap-x-2 pt-1">
          <p className="price">{formatUsd(product.price)}</p>
          <p className={`text-xs font-medium ${AVAILABILITY_STYLES[availability.status]}`}>{availability.label}</p>
        </div>
      </div>

      {availability.status === 'out' ? (
        <button type="button" className="btn btn-outline btn-sm btn-block" onClick={() => requestStockAlert(product)}>
          <BellIcon size={16} />
          Notify me{' '}
          <span className="sr-only">when {product.name} is back in stock</span>
        </button>
      ) : (
        <button type="button" className="btn btn-primary btn-sm btn-block" onClick={() => addItem(product)}>
          Add to cart
          <span className="sr-only">: {product.name}</span>
        </button>
      )}
    </article>
  )
}
