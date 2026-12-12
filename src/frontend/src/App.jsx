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
import { ComingSoonPage } from './features/home/ComingSoonPage.jsx'
import { HomePage } from './features/home/HomePage.jsx'
import { useHashRoute } from './navigation.js'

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

function CurrentPage() {
  const route = useHashRoute()

  if (route.path === '/') {
    return <HomePage />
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
    </AuthProvider>
  )
}
