// Application shell: storefront header/footer, hash-based page selection, and providers.
import { AuthProvider } from './auth/AuthContext.jsx'
import { SiteFooter } from './components/layout/SiteFooter.jsx'
import { SiteHeader } from './components/layout/SiteHeader.jsx'
import { AccountPage } from './features/accounts/AccountPage.jsx'
import {
  ConfirmEmailChangePage,
  ForgotPasswordPage,
  LoginPage,
  RegisterPage,
  ResetPasswordPage,
  VerifyEmailPage,
} from './features/accounts/AuthPages.jsx'
import { DemoCartProvider } from './features/cart/DemoCartProvider.jsx'
import { AdminCatalogPage } from './features/catalog/admin/AdminCatalogPage.jsx'
import { BrandsPage, CategoriesPage } from './features/catalog/CatalogIndexPages.jsx'
import { CatalogNavProvider } from './features/catalog/CatalogNavContext.jsx'
import { ProductDetailPage } from './features/catalog/ProductDetailPage.jsx'
import { ProductListPage } from './features/catalog/ProductListPage.jsx'
import { ComingSoonPage } from './features/home/ComingSoonPage.jsx'
import { HomePage } from './features/home/HomePage.jsx'
import { matchRoute, useHashRoute } from './navigation.js'

// Account pages still use the legacy styles (src/styles/legacy.css) until they are migrated.
const LEGACY_PAGES = {
  '/register': RegisterPage,
  '/verify-email': VerifyEmailPage,
  '/login': LoginPage,
  '/forgot-password': ForgotPasswordPage,
  '/reset-password': ResetPasswordPage,
  '/confirm-email': ConfirmEmailChangePage,
  '/account': AccountPage,
}

const SCOPED_LISTINGS = [
  ['/category/:slug', 'category'],
  ['/brand/:slug', 'brand'],
]

function CatalogPage({ route }) {
  switch (route.path) {
    case '/products':
      return <ProductListPage scope={{ kind: 'all' }} params={route.params} />
    case '/search':
      return <ProductListPage scope={{ kind: 'search' }} params={route.params} />
    case '/categories':
      return <CategoriesPage />
    case '/brands':
      return <BrandsPage />
    case '/admin/catalog':
      return <AdminCatalogPage params={route.params} />
    default:
      break
  }

  for (const [pattern, kind] of SCOPED_LISTINGS) {
    const match = matchRoute(route.path, pattern)
    if (match) {
      // Keyed by slug so filters and state reset when moving between categories/brands.
      return <ProductListPage key={`${kind}:${match.slug}`} scope={{ kind, slug: match.slug }} params={route.params} />
    }
  }

  const product = matchRoute(route.path, '/product/:slug')
  if (product) {
    return <ProductDetailPage key={product.slug} slug={product.slug} params={route.params} />
  }
  return null
}

function CurrentPage() {
  const route = useHashRoute()

  if (route.path === '/') {
    return <HomePage />
  }

  const catalogPage = CatalogPage({ route })
  if (catalogPage) {
    return catalogPage
  }

  const LegacyPage = LEGACY_PAGES[route.path]
  if (LegacyPage) {
    return (
      <div className="legacy-page section container-page">
        <LegacyPage params={route.params} />
      </div>
    )
  }

  return <ComingSoonPage path={route.path} params={route.params} />
}

export default function App() {
  return (
    <AuthProvider>
      <CatalogNavProvider>
        <DemoCartProvider>
          <div className="flex min-h-dvh flex-col">
            <a
              className="skip-link-ds"
              href="#main-content"
              onClick={(event) => {
                // Hash routing owns the URL fragment: move focus without changing the route.
                event.preventDefault()
                document.getElementById('main-content')?.focus()
              }}
            >
              Skip to main content
            </a>
            <SiteHeader />
            <main id="main-content" className="flex-1" tabIndex={-1}>
              <CurrentPage />
            </main>
            <SiteFooter />
          </div>
        </DemoCartProvider>
      </CatalogNavProvider>
    </AuthProvider>
  )
}
