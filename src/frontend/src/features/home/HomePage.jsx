// Storefront home page. Uses SAMPLE data (src/data/sampleCatalog.js) until Catalog/Inventory APIs exist.
import { FEATURED_PRODUCT_SLUGS, newArrivals, productBySlug, topRated } from '../../data/sampleCatalog.js'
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

const FEATURED = FEATURED_PRODUCT_SLUGS.map(productBySlug)

export function HomePage() {
  return (
    <>
      <HeroSection />
      <BenefitsBar />
      <CategoryGrid />
      <ProductGridSection
        id="featured-title"
        title="Featured products"
        products={FEATURED}
        action={{ href: '#/products', label: 'View all' }}
      />
      <PromoBanners />
      <ProductRail id="new-title" title="New arrivals" products={newArrivals()} action={{ href: '#/products?sort=newest', label: 'See all' }} />
      <ProductRail id="top-rated-title" title="Top rated by customers" products={topRated(6)} />
      <BrandStrip />
      <AccountBand />
    </>
  )
}
