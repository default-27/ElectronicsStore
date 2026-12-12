// Store currency is USD only (Phase 02 §1.10); no currency selection or FX.
const usd = new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD' })

export function formatUsd(amount) {
  return usd.format(amount)
}

const LOW_STOCK_THRESHOLD = 5

/** Availability label as Inventory will expose it: in stock, low stock, or out of stock. */
export function availabilityOf(stock) {
  if (stock <= 0) {
    return { status: 'out', label: 'Out of stock' }
  }
  if (stock <= LOW_STOCK_THRESHOLD) {
    return { status: 'low', label: `Only ${stock} left` }
  }
  return { status: 'in', label: 'In stock' }
}
