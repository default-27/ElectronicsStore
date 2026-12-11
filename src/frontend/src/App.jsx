// Application shell: layout landmarks, account navigation and hash-based page selection.
import { AuthProvider } from './auth/AuthContext.jsx'
import { useAuth } from './auth/useAuth.js'
import { AccountPage } from './features/accounts/AccountPage.jsx'
import {
  ConfirmEmailChangePage,
  ForgotPasswordPage,
  LoginPage,
  RegisterPage,
  ResetPasswordPage,
  VerifyEmailPage,
} from './features/accounts/AuthPages.jsx'
import { navigate, useHashRoute } from './navigation.js'

const CURRENT_YEAR = new Date().getFullYear()

const PAGES = {
  '/register': RegisterPage,
  '/verify-email': VerifyEmailPage,
  '/login': LoginPage,
  '/forgot-password': ForgotPasswordPage,
  '/reset-password': ResetPasswordPage,
  '/confirm-email': ConfirmEmailChangePage,
  '/account': AccountPage,
}

function AccountNav() {
  const { status, profile, signOut } = useAuth()

  if (status === 'loading') {
    return null
  }

  if (status === 'signed-in') {
    return (
      <nav aria-label="Account" className="app-nav">
        <a href="#/account">{profile?.firstName ? `Hi, ${profile.firstName}` : 'Account'}</a>
        <button
          type="button"
          className="link-button"
          onClick={async () => {
            await signOut().catch(() => {})
            navigate('/login', { signedOut: '1' })
          }}
        >
          Sign out
        </button>
      </nav>
    )
  }

  return (
    <nav aria-label="Account" className="app-nav">
      <a href="#/login">Sign in</a>
      <a href="#/register">Create account</a>
    </nav>
  )
}

function CurrentPage() {
  const route = useHashRoute()
  const Page = PAGES[route.path]
  return Page ? <Page params={route.params} /> : null
}

export default function App() {
  return (
    <AuthProvider>
      <div className="app-shell">
        <a className="skip-link" href="#main-content">
          Skip to main content
        </a>
        <header className="app-header">
          <a className="app-brand" href="/">
            Electronics Store
          </a>
          <AccountNav />
        </header>
        <main id="main-content" className="app-main" tabIndex={-1}>
          <CurrentPage />
        </main>
        <footer className="app-footer">
          <small>&copy; {CURRENT_YEAR} Electronics Store</small>
        </footer>
      </div>
    </AuthProvider>
  )
}
