// Product page: gallery (variant images take precedence over shared ones), option selectors that pick the
// variant, its SKU/price/availability, specifications, and the breadcrumb of the category the customer came from.
import { useState } from 'react'
import { ApiError } from '../../api/httpClient.js'
import { availabilityLabel, formatUsd } from '../../lib/format.js'
import { useDemoCart } from '../cart/demoCartState.js'
import { ProductImage } from '../home/ProductCard.jsx'
import { catalogApi } from './catalogApi.js'
import { findVariant, formatAttributeValue, sameValue } from './productOptions.js'
import { Breadcrumb, ErrorState, LoadingState, NotFoundState } from './StatusViews.jsx'
import { useApiData } from './useApiData.js'

function Gallery({ images, productName }) {
  const [index, setIndex] = useState(0)
  const current = images[Math.min(index, images.length - 1)]

  return (
    <div className="stack-sm">
      <div className="media-frame aspect-square overflow-hidden rounded-lg bg-surface-muted">
        <ProductImage
          image={current ? { url: current.url, altText: current.altText ?? productName } : null}
          w={800}
          h={800}
          widths={[480, 800, 1200]}
          sizes="(min-width: 62rem) 45vw, 100vw"
          loading="eager"
          className="media-cover"
        />
      </div>
      {images.length > 1 && (
        <ul className="flex flex-wrap gap-2" aria-label="Product images">
          {images.map((image, i) => (
            <li key={image.mediaId}>
              <button
                type="button"
                className={`size-16 overflow-hidden rounded-md border ${i === index ? 'border-brand-600' : 'border-border'}`}
                aria-label={`Show image ${i + 1} of ${images.length}`}
                aria-pressed={i === index}
                onClick={() => setIndex(i)}
              >
                <ProductImage image={{ url: image.url, altText: '' }} w={64} h={64} className="media-cover" />
              </button>
            </li>
          ))}
        </ul>
      )}
    </div>
  )
}

function OptionSelectors({ optionLabels, variants, selected, onSelect }) {
  const attributes = optionLabels.filter((attribute) => variants.some((v) => v.optionValues[attribute.key] !== undefined))
  if (variants.length <= 1 || attributes.length === 0) {
    return null
  }
  return (
    <div className="stack">
      {attributes.map((attribute) => {
        const values = [...new Set(variants.map((v) => v.optionValues[attribute.key]).filter((v) => v !== undefined).map(String))]
        return (
          <fieldset key={attribute.key} className="stack-sm">
            <legend className="field-label">
              {attribute.label}: <span className="font-normal">{formatAttributeValue(attribute, selected.optionValues[attribute.key])}</span>
            </legend>
            <div className="cluster">
              {values.map((value) => {
                const active = sameValue(selected.optionValues[attribute.key], value)
                return (
                  <button
                    key={value}
                    type="button"
                    aria-pressed={active}
                    className={`btn btn-sm ${active ? 'btn-primary' : 'btn-outline'}`}
                    onClick={() => onSelect(attribute.key, value)}
                  >
                    {formatAttributeValue(attribute, value)}
                  </button>
                )
              })}
            </div>
          </fieldset>
        )
      })}
    </div>
  )
}

function PurchasePanel({ product, variant }) {
  const { addItem } = useDemoCart()
  const availability = availabilityLabel(variant.availability.status, variant.availability.availableQuantity)
  const soldOut = availability.status === 'out' || variant.availability.availableQuantity === 0
  const canBuy = variant.isPurchasable && !soldOut

  return (
    <div className="stack-sm">
      <p className="price price-lg">{formatUsd(variant.price)}</p>
      <p className="text-sm text-ink-muted">
        SKU <span className="font-mono">{variant.sku}</span>
      </p>
      <p className={`text-sm font-medium ${availability.status === 'in' ? 'text-success' : 'text-ink-muted'}`} aria-live="polite">
        {availability.label ?? 'Availability is confirmed at checkout.'}
      </p>
      <button
        type="button"
        className="btn btn-primary btn-lg"
        disabled={!canBuy}
        onClick={() => addItem({ name: `${product.name} (${variant.displayName})` })}
      >
        {soldOut ? 'Out of stock' : 'Add to cart'}
      </button>
      <p className="text-xs text-ink-muted">Limit {variant.maxPerCheckoutQuantity} per order.</p>
    </div>
  )
}

function Specifications({ labels, values }) {
  const rows = labels.map((attribute) => ({ attribute, value: formatAttributeValue(attribute, values?.[attribute.key]) })).filter((r) => r.value)
  if (rows.length === 0) {
    return null
  }
  return (
    <section aria-labelledby="specs-title" className="stack-sm">
      <h2 id="specs-title">Specifications</h2>
      <table className="w-full text-sm">
        <tbody>
          {rows.map(({ attribute, value }) => (
            <tr key={attribute.key} className="border-b border-border">
              <th scope="row" className="py-2 pr-4 text-left font-medium text-ink-secondary">
                {attribute.label}
              </th>
              <td className="py-2">{value}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </section>
  )
}

function ProductDetail({ product }) {
  const [selectedId, setSelectedId] = useState(product.variants[0]?.variantId)
  const variant = product.variants.find((v) => v.variantId === selectedId) ?? product.variants[0]

  const onSelect = (key, value) => {
    const selection = { ...variant.optionValues, [key]: value }
    const next = findVariant(product.variants, selection, key)
    if (next) {
      setSelectedId(next.variantId)
    }
  }

  const sharedImages = product.images.filter((image) => !image.variantId)
  const images = variant?.images?.length ? variant.images : sharedImages
  const breadcrumb = product.breadcrumb.map((c) => ({ label: c.name, href: `#/category/${encodeURIComponent(c.slug)}` }))

  return (
    <article aria-labelledby="product-title" className="section container-page stack-lg">
      <Breadcrumb items={[...breadcrumb, { label: product.name }]} />
      <div className="grid gap-8 lg:grid-cols-2">
        <Gallery key={variant?.variantId} images={images} productName={product.name} />
        <div className="stack">
          {product.brand && (
            <a href={`#/brand/${encodeURIComponent(product.brand.slug)}`} className="product-meta link-muted w-fit">
              {product.brand.name}
            </a>
          )}
          <h1 id="product-title">{product.name}</h1>
          {(product.modelName || product.modelNumber) && (
            <p className="text-sm text-ink-muted">{[product.modelName, product.modelNumber && `Model ${product.modelNumber}`].filter(Boolean).join(' · ')}</p>
          )}
          {variant ? (
            <>
              <OptionSelectors optionLabels={product.optionLabels} variants={product.variants} selected={variant} onSelect={onSelect} />
              <PurchasePanel product={product} variant={variant} />
            </>
          ) : (
            <p className="text-ink-muted">This product is not available right now.</p>
          )}
          {product.description && <p className="text-ink-secondary whitespace-pre-line">{product.description}</p>}
        </div>
      </div>
      <Specifications labels={product.specificationLabels} values={product.specifications} />
    </article>
  )
}

export function ProductDetailPage({ slug, params = {} }) {
  const result = useApiData((signal) => catalogApi.getProduct(slug, params.via, signal), `${slug}|${params.via ?? ''}`)

  if (result.status === 'loading') {
    return (
      <div className="section container-page">
        <LoadingState label="Loading product…" />
      </div>
    )
  }
  if (result.status === 'error') {
    if (result.error instanceof ApiError && result.error.status === 404) {
      return (
        <NotFoundState title="Product not found">
          <p className="text-ink-secondary">This product may no longer be available.</p>
        </NotFoundState>
      )
    }
    return (
      <div className="section container-page">
        <ErrorState error={result.error} onRetry={result.reload} />
      </div>
    )
  }
  return <ProductDetail key={result.data.productId} product={result.data} />
}
