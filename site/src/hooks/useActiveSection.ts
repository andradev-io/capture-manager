import { useEffect, useState } from 'react'

/** Id of the section currently under the top of the viewport, for the top bar's current-item state. */
export function useActiveSection(ids: string[]): string | null {
  const [active, setActive] = useState<string | null>(null)

  useEffect(() => {
    const sections = ids.map((id) => document.getElementById(id)).filter((element) => element !== null)
    // A section is current while it crosses a line a little below the sticky bar.
    const observer = new IntersectionObserver(
      (entries) => {
        for (const entry of entries) if (entry.isIntersecting) setActive(entry.target.id)
      },
      { rootMargin: '-80px 0px -75% 0px' },
    )
    for (const section of sections) observer.observe(section)
    const clearAtTop = () => window.scrollY < 200 && setActive(null)
    window.addEventListener('scroll', clearAtTop, { passive: true })
    return () => {
      observer.disconnect()
      window.removeEventListener('scroll', clearAtTop)
    }
  }, [ids])

  return active
}
