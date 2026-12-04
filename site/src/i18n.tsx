import { createContext, useCallback, useContext, useEffect, useMemo, useState } from 'react'
import type { ReactNode } from 'react'
import { CONTENT, detectLanguage, isLanguage } from './content'
import type { Content, Language } from './content'

const STORAGE_KEY = 'capture-manager.language'
const QUERY_KEY = 'lang'

interface LanguageState {
  language: Language
  content: Content
  setLanguage: (language: Language) => void
}

const LanguageContext = createContext<LanguageState | null>(null)

/** `?lang=` wins (shareable links), then the visitor's earlier choice, then the browser language. */
function initialLanguage(): Language {
  const fromQuery = new URLSearchParams(window.location.search).get(QUERY_KEY)
  if (isLanguage(fromQuery)) return fromQuery
  try {
    const stored = window.localStorage.getItem(STORAGE_KEY)
    if (isLanguage(stored)) return stored
  } catch {
    /* storage can be blocked; fall through to the browser language */
  }
  return detectLanguage(window.navigator.language)
}

export function LanguageProvider({ children }: { children: ReactNode }) {
  const [language, setCurrent] = useState<Language>(initialLanguage)
  const content = CONTENT[language]

  useEffect(() => {
    document.documentElement.lang = language === 'pt' ? 'pt-BR' : 'en'
    document.title = content.meta.title
    document.querySelector('meta[name="description"]')?.setAttribute('content', content.meta.description)
  }, [language, content])

  const setLanguage = useCallback((next: Language) => {
    setCurrent(next)
    try {
      window.localStorage.setItem(STORAGE_KEY, next)
    } catch {
      /* the choice then lasts for this visit only */
    }
  }, [])

  const value = useMemo(() => ({ language, content, setLanguage }), [language, content, setLanguage])
  return <LanguageContext.Provider value={value}>{children}</LanguageContext.Provider>
}

// eslint-disable-next-line react-refresh/only-export-components
export function useLanguage(): LanguageState {
  const state = useContext(LanguageContext)
  if (!state) throw new Error('useLanguage must be used inside LanguageProvider')
  return state
}
