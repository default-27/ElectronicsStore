// Storefront header: sticky main bar (logo, search, account, cart), category strip on large screens,
// and a slide-in category drawer on small screens.
import { useEffect, useId, useRef, useState } from 'react'
import { useAuth } from '../../auth/useAuth.js'
import { useCatalogNav } from '../../features/catalog/catalogNavState.js'
import { useDemoCart } from '../../features/cart/demoCartState.js'
import { navigate } from '../../navigation.js'
import { CartIcon, CloseIcon, MenuIcon, SearchIcon, UserIcon } from '../ui/Icons.jsx'

export function BrandLogo({ onDark = true }) {
  return (
    <a href="#/" className="flex shrink-0 items-center gap-2 no-underline" aria-label="Electronics Store home">
      <span
        aria-hidden="true"
        className="grid size-9 place-items-center rounded-md bg-accent-400 text-lg font-bold text-ink"
      >
        E
      </span>
      <span className={`text-lg font-bold leading-tight tracking-tight ${onDark ? 'text-white' : 'text-ink'}`}>
        Electronics<span className={onDark ? 'text-accent-300' : 'text-brand-600'}>Store</span>
      </span>
    </a>
  )
}

function SearchForm({ id }) {
  const onSubmit = (event) => {
    event.preventDefault()
    const query = new FormData(event.currentTarget).get('q')?.toString().trim()
    navigate('/search', query ? { q: query } : undefined)
  }

  return (
    <form role="search" className="search-bar" onSubmit={onSubmit}>
      <label htmlFor={id} className="sr-only">
        Search products
      </label>
      <input
        id={id}
        name="q"
        type="search"
        className="field-input border-transparent"
        placeholder="Search laptops, phones, headphones…"
        autoComplete="off"
      />
      <button type="submit" className="btn btn-accent btn-icon" aria-label="Search">
        <SearchIcon size={20} />
      </button>
    </form>
  )
}

function AccountLinks() {
  const { status, profile, signOut } = useAuth()

  if (status === 'signed-in') {
    return (
      <div className="flex items-center gap-1">
        {profile?.roles?.includes('ADMIN') && (
          <a href="#/admin/catalog" className="btn btn-ghost btn-sm text-white hover:bg-white/10 hover:text-white">
            Admin
          </a>
        )}
        <a href="#/account" className="btn btn-ghost btn-sm text-white hover:bg-white/10 hover:text-white">
          <UserIcon size={20} />
          <span className="sr-only sm:not-sr-only">Hi, {profile?.firstName ?? 'there'}</span>
        </a>
        <button
          type="button"
          className="btn btn-ghost btn-sm hidden text-white hover:bg-white/10 hover:text-white md:inline-flex"
          onClick={async () => {
            await signOut().catch(() => {})
            navigate('/login', { signedOut: '1' })
          }}
        >
          Sign out
        </button>
      </div>
    )
  }

  return (
    <a
      href="#/login"
      className="btn btn-ghost btn-sm text-white hover:bg-white/10 hover:text-white"
      aria-busy={status === 'loading' || undefined}
    >
      <UserIcon size={20} />
      <span>Sign in</span>
    </a>
  )
}

function CartLink() {
  const { count } = useDemoCart()
  return (
    <a
      href="#/cart"
      className="btn btn-ghost btn-sm relative text-white hover:bg-white/10 hover:text-white"
      aria-label={`Cart, ${count} ${count === 1 ? 'item' : 'items'}`}
    >
      <CartIcon size={22} />
      <span className="hidden lg:inline">Cart</span>
      <span className="badge badge-count absolute -top-1 left-6 lg:static" aria-hidden="true">
        {count}
      </span>
    </a>
  )
}

function CategoryDrawer({ open, onClose }) {
  const { categories } = useCatalogNav()
  const closeRef = useRef(null)
  const titleId = useId()

  useEffect(() => {
    if (!open) {
      return undefined
    }
    closeRef.current?.focus()
    const onKey = (event) => event.key === 'Escape' && onClose()
    document.addEventListener('keydown', onKey)
    document.body.style.overflow = 'hidden'
    return () => {
      document.removeEventListener('keydown', onKey)
      document.body.style.overflow = ''
    }
  }, [open, onClose])

  if (!open) {
    return null
  }

  return (
    <div className="fixed inset-0 z-50 lg:hidden">
      <button type="button" aria-label="Close menu" tabIndex={-1} className="absolute inset-0 bg-ink/50" onClick={onClose} />
      <div
        role="dialog"
        aria-modal="true"
        aria-labelledby={titleId}
        className="absolute inset-y-0 left-0 flex w-[min(20rem,85vw)] flex-col rounded-r-xl bg-surface shadow-overlay"
      >
        <div className="flex items-center justify-between border-b border-border px-4 py-3">
          <h2 id={titleId} className="text-lg">
            Shop by category
          </h2>
          <button ref={closeRef} type="button" className="btn btn-ghost btn-icon" aria-label="Close menu" onClick={onClose}>
            <CloseIcon size={22} />
          </button>
        </div>
        <nav aria-label="Categories" className="flex-1 overflow-y-auto py-2">
          <ul>
            {categories.map((category) => (
              <li key={category.categoryId}>
                <a
                  href={`#/category/${encodeURIComponent(category.slug)}`}
                  onClick={onClose}
                  className="flex min-h-11 items-center justify-between px-4 text-ink no-underline hover:bg-surface-muted hover:text-brand-700"
                >
                  {category.name}
                  <span className="text-sm text-ink-muted">{category.productCount}</span>
                </a>
              </li>
            ))}
          </ul>
          <div className="mt-2 border-t border-border px-4 pt-3">
            <a href="#/brands" onClick={onClose} className="link-muted flex min-h-11 items-center">
              All brands
            </a>
            <a href="#/account" onClick={onClose} className="link-muted flex min-h-11 items-center">
              Your account
            </a>
          </div>
        </nav>
      </div>
    </div>
  )
}

export function SiteHeader() {
  const { categories } = useCatalogNav()
  const [menuOpen, setMenuOpen] = useState(false)
  const searchId = useId()
  const mobileSearchId = useId()

  return (
    <header className="sticky top-0 z-40 shadow-sticky">
      <div className="hidden bg-night text-on-night sm:block">
        <div className="container-page flex h-9 items-center justify-between text-xs">
          <p>Prices in USD · Secure online payments</p>
          <p className="hidden md:block">Earn reward points on every eligible order</p>
        </div>
      </div>

      <div className="bg-brand-700 text-white">
        <div className="container-page flex h-(--header-h) items-center gap-2 md:gap-4">
          <button
            type="button"
            className="btn btn-ghost btn-icon -ml-2 text-white hover:bg-white/10 hover:text-white lg:hidden"
            aria-label="Open categories menu"
            aria-expanded={menuOpen}
            onClick={() => setMenuOpen(true)}
          >
            <MenuIcon />
          </button>
          <BrandLogo />
          <div className="mx-2 hidden flex-1 md:block lg:mx-8">
            <SearchForm id={searchId} />
          </div>
          <div className="ml-auto flex items-center gap-1 md:ml-0">
            <AccountLinks />
            <CartLink />
          </div>
        </div>
        <div className="container-page pb-3 md:hidden">
          <SearchForm id={mobileSearchId} />
        </div>
      </div>

      <nav aria-label="Categories" className="hidden border-b border-border bg-brand-50 lg:block">
        <ul className="container-page flex h-11 items-center gap-1">
          {categories.map((category) => (
            <li key={category.categoryId}>
              <a
                href={`#/category/${encodeURIComponent(category.slug)}`}
                className="inline-flex h-9 items-center rounded-sm px-3 text-sm font-medium text-ink no-underline hover:bg-brand-100 hover:text-brand-800"
              >
                {category.name}
              </a>
            </li>
          ))}
          <li className="ml-auto">
            <a href="#/products" className="inline-flex h-9 items-center px-3 text-sm font-semibold text-brand-700">
              All products
            </a>
          </li>
          <li>
            <a href="#/brands" className="inline-flex h-9 items-center px-3 text-sm font-semibold text-brand-700">
              All brands
            </a>
          </li>
        </ul>
      </nav>

      <CategoryDrawer open={menuOpen} onClose={() => setMenuOpen(false)} />
    </header>
  )
}
