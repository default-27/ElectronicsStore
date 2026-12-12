import { useCallback, useMemo, useRef, useState } from 'react'
import { DemoCartContext } from './demoCartState.js'

export function DemoCartProvider({ children }) {
  const [count, setCount] = useState(0)
  const [announcement, setAnnouncement] = useState('')
  const timer = useRef(null)

  const announce = useCallback((message) => {
    setAnnouncement(message)
    window.clearTimeout(timer.current)
    timer.current = window.setTimeout(() => setAnnouncement(''), 4000)
  }, [])

  const value = useMemo(
    () => ({
      count,
      announcement,
      addItem: (product) => {
        setCount((current) => current + 1)
        announce(`${product.name} added to your cart (demo).`)
      },
      requestStockAlert: (product) => announce(`We'll email you when ${product.name} is back in stock (demo).`),
    }),
    [count, announcement, announce],
  )

  return (
    <DemoCartContext.Provider value={value}>
      {children}
      <div role="status" aria-live="polite" className="toast-region">
        {announcement && <p className="toast">{announcement}</p>}
      </div>
    </DemoCartContext.Provider>
  )
}
