import { useRef } from 'react'
import { useAuth } from '../../auth/useAuth.js'
import {
  BadgeCheckIcon,
  BellIcon,
  ChevronLeftIcon,
  ChevronRightIcon,
  GiftIcon,
  ShieldIcon,
  TagIcon,
} from '../../components/ui/Icons.jsx'
import { CATEGORY_PHOTOS, PHOTOS, SAMPLE_COUPON, unsplashSrcSet, unsplashUrl } from '../../data/siteImagery.js'
import { formatUsd } from '../../lib/format.js'
import { catalogApi } from '../catalog/catalogApi.js'
import { useCatalogNav } from '../catalog/catalogNavState.js'
import { ErrorState, LoadingState } from '../catalog/StatusViews.jsx'
import { useApiData } from '../catalog/useApiData.js'
import { ProductCard } from './ProductCard.jsx'

function SectionHeader({ id, title, action }) {
  return (
    <div className="section-header">
      <h2 id={id}>{title}</h2>
      {action && (
        <a href={action.href} className="link inline-flex items-center gap-1 text-sm font-semibold no-underline hover:underline">
          {action.label}
          <ChevronRightIcon size={16} />
        </a>
      )}
    </div>
  )
}

export function HeroSection() {
  const { status } = useAuth()

  return (
    <section aria-labelledby="hero-title" className="container-page pt-4 md:pt-6">
      <div className="grid gap-3 md:gap-4 lg:grid-cols-3">
        <div className="relative isolate overflow-hidden rounded-lg bg-night lg:col-span-2">
          <img
            src={unsplashUrl(PHOTOS.teamLaptops, { w: 1200, h: 600 })}
            srcSet={unsplashSrcSet(PHOTOS.teamLaptops, [640, 960, 1280, 1600])}
            sizes="(min-width: 62rem) 66vw, 100vw"
            alt=""
            width="1200"
            height="600"
            fetchPriority="high"
            className="absolute inset-0 -z-10 size-full object-cover opacity-45"
          />
          <div className="absolute inset-0 -z-10 bg-linear-to-r from-night via-night/80 to-night/10" />
          <div className="flex min-h-80 flex-col justify-center gap-4 p-6 sm:p-10 md:min-h-96 lg:p-12">
            <p className="badge badge-info w-fit">New season tech</p>
            <h1 id="hero-title" className="max-w-lg text-white">
              Upgrade your setup with the latest laptops and audio
            </h1>
            <p className="max-w-md text-on-night">
              Compare specs, check live stock, and pay securely online. Every price is in USD.
            </p>
            <div className="cluster pt-2">
              <a href="#/category/laptops" className="btn btn-accent btn-lg">
                Shop laptops
              </a>
              <a href="#/category/audio" className="btn btn-outline btn-lg border-white/40 bg-transparent text-white hover:bg-white/10 hover:text-white">
                Explore audio
              </a>
            </div>
          </div>
        </div>

        <div className="grid gap-3 sm:grid-cols-2 md:gap-4 lg:grid-cols-1">
          <div className="flex flex-col justify-between gap-3 rounded-lg bg-accent-300 p-6">
            <div className="stack-sm">
              <TagIcon size={28} />
              <h2 className="text-xl">
                {SAMPLE_COUPON.percentOff}% off your first order
              </h2>
              <p className="text-sm text-ink-secondary">
                Use code{' '}
                <strong className="rounded-sm bg-white px-1.5 py-0.5 font-mono font-semibold tracking-wider">
                  {SAMPLE_COUPON.code}
                </strong>{' '}
                at checkout on orders from {formatUsd(SAMPLE_COUPON.minimumOrder)}.
              </p>
            </div>
            <a href="#/help/coupons-and-rewards" className="link w-fit text-sm font-semibold text-ink">
              Coupon terms
            </a>
          </div>
          <div className="flex flex-col justify-between gap-3 rounded-lg bg-brand-50 p-6">
            <div className="stack-sm">
              <GiftIcon size={28} className="text-brand-700" />
              <h2 className="text-xl">Earn reward points</h2>
              <p className="text-sm text-ink-secondary">
                Get 1 point for every {formatUsd(1000)} you spend and redeem it on a future order.
              </p>
            </div>
            {status === 'signed-in' ? (
              <a href="#/account" className="btn btn-primary btn-sm w-fit">
                View your account
              </a>
            ) : (
              <a href="#/register" className="btn btn-primary btn-sm w-fit">
                Create an account
              </a>
            )}
          </div>
        </div>
      </div>
    </section>
  )
}

const BENEFITS = [
  { icon: ShieldIcon, title: 'Secure online payments', text: 'Card payments are processed by our payment provider.' },
  { icon: BadgeCheckIcon, title: 'Verified reviews', text: 'Ratings come from customers who bought the product.' },
  { icon: BellIcon, title: 'Back-in-stock alerts', text: 'Get an email the moment an item is available again.' },
  { icon: GiftIcon, title: 'Coupons and rewards', text: 'Save with coupons or redeem your reward points.' },
]

export function BenefitsBar() {
  return (
    <section aria-label="Why shop with us" className="container-page pt-6">
      <ul className="grid grid-cols-1 gap-3 rounded-lg border border-border p-4 sm:grid-cols-2 lg:grid-cols-4 lg:gap-6 lg:p-5">
        {BENEFITS.map(({ icon: Icon, title, text }) => (
          <li key={title} className="flex items-start gap-3">
            <span className="grid size-10 shrink-0 place-items-center rounded-full bg-brand-50 text-brand-700">
              <Icon size={20} />
            </span>
            <div>
              <p className="text-sm font-semibold">{title}</p>
              <p className="text-sm text-ink-muted">{text}</p>
            </div>
          </li>
        ))}
      </ul>
    </section>
  )
}

function CategoryArt({ category }) {
  const photo = CATEGORY_PHOTOS[category.slug]
  if (!photo) {
    return (
      <span aria-hidden="true" className="grid size-full place-items-center text-3xl font-bold text-brand-700">
        {category.name.charAt(0)}
      </span>
    )
  }
  return (
    <img
      src={unsplashUrl(photo, { w: 224, h: 224 })}
      alt=""
      width="112"
      height="112"
      loading="lazy"
      decoding="async"
      className="size-full object-cover transition-transform duration-300 group-hover:scale-105"
    />
  )
}

export function CategoryGrid() {
  const { status, categories, error, reload } = useCatalogNav()
  return (
    <section aria-labelledby="categories-title" className="section container-page">
      <SectionHeader id="categories-title" title="Shop by category" action={{ href: '#/categories', label: 'All categories' }} />
      {status === 'loading' && <LoadingState label="Loading categories…" />}
      {status === 'error' && <ErrorState error={error} onRetry={reload} />}
      <ul className="grid grid-cols-3 gap-x-3 gap-y-5 sm:grid-cols-5 xl:grid-cols-9">
        {categories.map((category) => (
          <li key={category.categoryId}>
            <a href={`#/category/${encodeURIComponent(category.slug)}`} className="group flex flex-col items-center gap-2 text-center no-underline">
              <span className="block aspect-square w-full max-w-28 overflow-hidden rounded-full border border-border bg-surface-muted transition-shadow group-hover:shadow-card-hover">
                <CategoryArt category={category} />
              </span>
              <span className="text-sm font-semibold text-ink group-hover:text-brand-700">{category.name}</span>
              <span className="-mt-2 text-xs text-ink-muted">
                {category.productCount} {category.productCount === 1 ? 'product' : 'products'}
              </span>
            </a>
          </li>
        ))}
      </ul>
    </section>
  )
}

/** Loads products for a home section; renders nothing when the catalog has none to show. */
function useHomeProducts(params, key) {
  return useApiData((signal) => catalogApi.searchProducts(params, signal), key)
}

function ProductsState({ result, children }) {
  if (result.status === 'loading') return <LoadingState label="Loading products…" />
  if (result.status === 'error') return <ErrorState error={result.error} onRetry={result.reload} />
  return children(result.data.items)
}

export function ProductGridSection({ id, title, query, action }) {
  const result = useHomeProducts(query, `${id}:${JSON.stringify(query)}`)
  if (result.status === 'ready' && result.data.items.length === 0) {
    return null
  }
  return (
    <section aria-labelledby={id} className="section container-page pt-0">
      <SectionHeader id={id} title={title} action={action} />
      <ProductsState result={result}>
        {(products) => (
          <ul className="grid-products">
            {products.map((product) => (
              <li key={product.productId}>
                <ProductCard product={product} />
              </li>
            ))}
          </ul>
        )}
      </ProductsState>
    </section>
  )
}

export function ProductRail({ id, title, query, action }) {
  const listRef = useRef(null)
  const result = useHomeProducts(query, `${id}:${JSON.stringify(query)}`)
  if (result.status === 'ready' && result.data.items.length === 0) {
    return null
  }
  const scrollBy = (direction) => {
    const list = listRef.current
    list?.scrollBy({ left: direction * list.clientWidth * 0.9, behavior: 'smooth' })
  }

  return (
    <section aria-labelledby={id} className="section container-page pt-0">
      <div className="section-header">
        <h2 id={id}>{title}</h2>
        <div className="flex items-center gap-2">
          {action && (
            <a href={action.href} className="link mr-2 text-sm font-semibold no-underline hover:underline">
              {action.label}
            </a>
          )}
          <button type="button" className="btn btn-outline btn-icon btn-sm hidden md:inline-flex" aria-label={`Scroll ${title} back`} onClick={() => scrollBy(-1)}>
            <ChevronLeftIcon size={18} />
          </button>
          <button type="button" className="btn btn-outline btn-icon btn-sm hidden md:inline-flex" aria-label={`Scroll ${title} forward`} onClick={() => scrollBy(1)}>
            <ChevronRightIcon size={18} />
          </button>
        </div>
      </div>
      <ProductsState result={result}>
        {(products) => (
          <ul ref={listRef} className="rail">
            {products.map((product) => (
              <li key={product.productId} className="rail-item">
                <ProductCard product={product} />
              </li>
            ))}
          </ul>
        )}
      </ProductsState>
    </section>
  )
}

const PROMOS = [
  {
    id: 'promo-gaming',
    eyebrow: 'Gaming',
    title: 'Build a setup that keeps up',
    text: 'Consoles, controllers and fast accessories in one place.',
    href: '#/category/gaming',
    cta: 'Shop gaming',
    photo: PHOTOS.gamingSetup,
  },
  {
    id: 'promo-audio',
    eyebrow: 'Audio',
    title: 'Sound that goes where you go',
    text: 'Noise-cancelling headphones, earbuds and portable speakers.',
    href: '#/category/audio',
    cta: 'Shop audio',
    photo: PHOTOS.headphonesYellow,
  },
]

export function PromoBanners() {
  return (
    <section aria-label="Featured collections" className="container-page pb-(--space-section)">
      <div className="grid gap-3 md:grid-cols-2 md:gap-4">
        {PROMOS.map((promo) => (
          <article key={promo.id} aria-labelledby={promo.id} className="relative isolate overflow-hidden rounded-lg bg-night">
            <img
              src={unsplashUrl(promo.photo, { w: 900, h: 450 })}
              srcSet={unsplashSrcSet(promo.photo, [480, 720, 960])}
              sizes="(min-width: 48rem) 50vw, 100vw"
              alt=""
              width="900"
              height="450"
              loading="lazy"
              decoding="async"
              className="absolute inset-0 -z-10 size-full object-cover opacity-55"
            />
            <div className="absolute inset-0 -z-10 bg-linear-to-t from-night via-night/70 to-transparent sm:bg-linear-to-r" />
            <div className="flex min-h-64 flex-col justify-end gap-2 p-6 sm:max-w-[70%] sm:justify-center lg:p-8">
              <p className="text-xs font-semibold uppercase tracking-wider text-accent-300">{promo.eyebrow}</p>
              <h2 id={promo.id} className="text-white">
                {promo.title}
              </h2>
              <p className="text-sm text-on-night">{promo.text}</p>
              <a href={promo.href} className="btn btn-accent btn-sm mt-2 w-fit">
                {promo.cta}
              </a>
            </div>
          </article>
        ))}
      </div>
    </section>
  )
}

export function BrandStrip() {
  const result = useApiData((signal) => catalogApi.listBrands({ pageSize: 8 }, signal), 'home-brands')
  const brands = result.data?.items ?? []
  if (result.status !== 'ready' || brands.length === 0) {
    return null
  }
  return (
    <section aria-labelledby="brands-title" className="section surface-tint">
      <div className="container-page">
        <SectionHeader id="brands-title" title="Shop by brand" action={{ href: '#/brands', label: 'All brands' }} />
        <ul className="grid grid-cols-2 gap-3 sm:grid-cols-4 lg:grid-cols-8">
          {brands.map((brand) => (
            <li key={brand.slug}>
              <a
                href={`#/brand/${encodeURIComponent(brand.slug)}`}
                className="flex h-16 items-center justify-center rounded-md border border-border bg-surface px-3 text-center text-sm font-bold tracking-wide text-ink-secondary no-underline transition hover:border-brand-600 hover:text-brand-700"
              >
                {brand.name}
              </a>
            </li>
          ))}
        </ul>
      </div>
    </section>
  )
}

export function AccountBand() {
  const { status } = useAuth()
  if (status === 'signed-in') {
    return null
  }

  return (
    <section aria-labelledby="account-band-title" className="section container-page">
      <div className="flex flex-col items-start gap-4 rounded-lg border border-brand-200 bg-brand-50 p-6 md:flex-row md:items-center md:justify-between lg:p-8">
        <div className="stack-sm">
          <h2 id="account-band-title">One account for everything</h2>
          <p className="text-ink-secondary">
            Keep one cart across your devices, save addresses, see your orders and invoices, and collect reward points.
          </p>
        </div>
        <div className="cluster shrink-0">
          <a href="#/register" className="btn btn-primary">
            Create account
          </a>
          <a href="#/login" className="btn btn-outline">
            Sign in
          </a>
        </div>
      </div>
    </section>
  )
}
