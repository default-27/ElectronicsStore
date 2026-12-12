// Storefront home page. Categories, brands and products come from the Catalog API; ratings arrive with
// Reviews (Phase 08) and stock with Inventory (Phase 03).
import {
  AccountBand,
  BenefitsBar,
  BrandStrip,
  CategoryGrid,
  HeroSection,
  ProductGridSection,
  ProductRail,
  PromoBanners,
} from './HomeSections.jsx'

const NEW_ARRIVALS_QUERY = { sort: 'newest', pageSize: 8 }
const UNDER_100_QUERY = { maxPrice: 100, sort: 'price_asc', pageSize: 10 }

export function HomePage() {
  return (
    <>
      <HeroSection />
      <BenefitsBar />
      <CategoryGrid />
      <ProductGridSection
        id="new-title"
        title="New arrivals"
        query={NEW_ARRIVALS_QUERY}
        action={{ href: '#/products?sort=newest', label: 'View all' }}
      />
      <PromoBanners />
      <ProductRail id="under-100-title" title="Under $100" query={UNDER_100_QUERY} action={{ href: '#/products?maxPrice=100&sort=price_asc', label: 'See all' }} />
      <BrandStrip />
      <AccountBand />
    </>
  )
}
