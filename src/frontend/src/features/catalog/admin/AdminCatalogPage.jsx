// /admin/catalog: catalog administration for ADMIN users. The UI gate only hides the screens; the API
// enforces the ADMIN policy on every request.
import { useAuth } from '../../../auth/useAuth.js'
import { hrefTo } from '../../../navigation.js'
import { LoadingState } from '../StatusViews.jsx'
import { ProductEditor } from './ProductEditor.jsx'
import { NewProduct, ProductList } from './ProductsAdmin.jsx'
import { BrandsAdmin, CategoriesAdmin } from './TaxonomyAdmin.jsx'

const TABS = [
  { id: 'products', label: 'Products' },
  { id: 'categories', label: 'Categories' },
  { id: 'brands', label: 'Brands' },
]

function Gate({ title, children }) {
  return (
    <section aria-labelledby="admin-gate-title" className="section container-page">
      <div className="container-prose stack items-start rounded-lg border border-border p-6">
        <h1 id="admin-gate-title">{title}</h1>
        {children}
      </div>
    </section>
  )
}

function TabContent({ tab, params }) {
  if (tab === 'categories') return <CategoriesAdmin />
  if (tab === 'brands') return <BrandsAdmin />
  if (params.product === 'new') return <NewProduct />
  if (params.product) return <ProductEditor key={params.product} productId={params.product} />
  return <ProductList params={params} />
}

export function AdminCatalogPage({ params = {} }) {
  const { status, profile } = useAuth()

  if (status === 'loading') {
    return (
      <div className="section container-page">
        <LoadingState />
      </div>
    )
  }
  if (status !== 'signed-in') {
    return (
      <Gate title="Sign in required">
        <p>Sign in with an administrator account to manage the catalog.</p>
        <a href="#/login" className="btn btn-primary">
          Sign in
        </a>
      </Gate>
    )
  }
  if (!profile?.roles?.includes('ADMIN')) {
    return (
      <Gate title="Not available">
        <p>Your account does not have access to catalog administration.</p>
        <a href="#/" className="btn btn-primary">
          Back to the store
        </a>
      </Gate>
    )
  }

  const tab = TABS.some((t) => t.id === params.tab) ? params.tab : 'products'
  return (
    <section aria-labelledby="admin-title" className="section container-page stack">
      <h1 id="admin-title">Catalog administration</h1>
      <nav aria-label="Catalog administration">
        <ul className="cluster border-b border-border pb-2">
          {TABS.map((t) => (
            <li key={t.id}>
              <a
                href={hrefTo('/admin/catalog', t.id === 'products' ? {} : { tab: t.id })}
                aria-current={t.id === tab ? 'page' : undefined}
                className={`btn btn-sm ${t.id === tab ? 'btn-primary' : 'btn-ghost'}`}
              >
                {t.label}
              </a>
            </li>
          ))}
        </ul>
      </nav>
      <TabContent tab={tab} params={params} />
    </section>
  )
}
