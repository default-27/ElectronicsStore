import { CATEGORIES } from '../../data/sampleCatalog.js'
import { BrandLogo } from './SiteHeader.jsx'

const CURRENT_YEAR = new Date().getFullYear()

const ACCOUNT_LINKS = [
  { href: '#/login', label: 'Sign in' },
  { href: '#/register', label: 'Create account' },
  { href: '#/account', label: 'Your account' },
  { href: '#/orders', label: 'Orders and invoices' },
]

const HELP_LINKS = [
  { href: '#/help/payments', label: 'Payments and security' },
  { href: '#/help/coupons-and-rewards', label: 'Coupons and reward points' },
  { href: '#/help/stock-alerts', label: 'Back-in-stock alerts' },
  { href: '#/help/reviews', label: 'Reviews and ratings' },
]

function FooterColumn({ title, links }) {
  return (
    <div>
      <h2 className="mb-3 text-sm font-semibold uppercase tracking-wide text-white">{title}</h2>
      <ul className="stack-sm">
        {links.map((link) => (
          <li key={link.href}>
            <a href={link.href} className="link-on-night text-sm">
              {link.label}
            </a>
          </li>
        ))}
      </ul>
    </div>
  )
}

export function SiteFooter() {
  return (
    <footer className="surface-night mt-auto">
      <div className="container-page grid gap-8 py-10 sm:grid-cols-2 lg:grid-cols-[1.4fr_1fr_1fr_1fr] lg:py-14">
        <div className="stack">
          <BrandLogo />
          <p className="max-w-xs text-sm text-on-night-muted">
            One store for laptops, phones, audio and more. Prices in USD, paid securely online.
          </p>
        </div>
        <FooterColumn
          title="Shop"
          links={CATEGORIES.slice(0, 6).map((c) => ({ href: `#/category/${c.slug}`, label: c.name }))}
        />
        <FooterColumn title="Account" links={ACCOUNT_LINKS} />
        <FooterColumn title="Help" links={HELP_LINKS} />
      </div>
      <div className="border-t border-white/10">
        <div className="container-page flex flex-col gap-2 py-4 text-xs text-on-night-muted sm:flex-row sm:items-center sm:justify-between">
          <small className="text-xs">&copy; {CURRENT_YEAR} Electronics Store</small>
          <small className="text-xs">
            Sample product photos from{' '}
            <a
              href="https://unsplash.com/?utm_source=electronics_store_dev&utm_medium=referral"
              className="link-on-night underline"
              target="_blank"
              rel="noreferrer"
            >
              Unsplash
            </a>
            . Products and brands shown are fictional test data.
          </small>
        </div>
      </div>
    </footer>
  )
}
