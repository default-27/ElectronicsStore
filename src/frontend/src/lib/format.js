// Store currency is USD only (Phase 02 §1.10); no currency selection or FX.
const usd = new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD' })

export function formatUsd(amount) {
  return usd.format(amount)
}

/** "$9.99" or "From $9.99" when variants have different prices. */
export function formatPriceRange(minPrice, maxPrice) {
  if (minPrice === null || minPrice === undefined) {
    return null
  }
  return maxPrice !== null && maxPrice !== undefined && maxPrice > minPrice ? `From ${formatUsd(minPrice)}` : formatUsd(minPrice)
}

/**
 * Customer-facing availability from Catalog's view of Inventory. UNKNOWN (Inventory not connected yet)
 * shows no label rather than guessing.
 */
export function availabilityLabel(status, quantity) {
  switch (status) {
    case 'IN_STOCK':
      return { status: 'in', label: quantity != null && quantity <= 5 ? `Only ${quantity} left` : 'In stock' }
    case 'OUT_OF_STOCK':
      return { status: 'out', label: 'Out of stock' }
    default:
      return { status: 'unknown', label: null }
  }
}
