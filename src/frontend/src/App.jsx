// Application shell only: page layout landmarks. Feature pages and routing arrive with their phases.
const CURRENT_YEAR = new Date().getFullYear()

export default function App() {
  return (
    <div className="app-shell">
      <a className="skip-link" href="#main-content">
        Skip to main content
      </a>
      <header className="app-header">
        <a className="app-brand" href="/">
          Electronics Store
        </a>
      </header>
      <main id="main-content" className="app-main" tabIndex={-1} />
      <footer className="app-footer">
        <small>&copy; {CURRENT_YEAR} Electronics Store</small>
      </footer>
    </div>
  )
}
