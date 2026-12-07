// All page copy and data lives in this folder so components stay presentational.
import { en } from './en'
import { pt } from './pt'
import type { Content, Language } from './types'

export type { Content, Language } from './types'

/** The release the page announces; update it with each release. */
export const RELEASE = '2.0.0'

export const REPO = 'https://github.com/codescovery/capture-manager'
export const OWNER_URL = 'https://andradev.io/'

const LATEST = `${REPO}/releases/latest/download`
export const LINKS = {
  installer: `${LATEST}/CodescoveryCaptureManager-win-Setup.exe`,
  portable: `${LATEST}/CodescoveryCaptureManager-win-Portable.zip`,
  releases: `${REPO}/releases`,
  release: `${REPO}/releases/tag/v${RELEASE}`,
  issues: `${REPO}/issues`,
  license: `${REPO}/blob/main/LICENSE`,
  docs: { en: `${REPO}#readme`, pt: `${REPO}/blob/main/README.pt-BR.md` },
  thirdPartyNotices: `${REPO}/blob/main/THIRD-PARTY-NOTICES.md`,
  codeSigning: `${REPO}/blob/main/CODE_SIGNING.md`,
  privacy: `${REPO}/blob/main/PRIVACY.md`,
  streamTesting: `${REPO}/blob/main/.claude/docs/stream-testing.md`,
} as const

export const SOURCE_SNIPPET = `git clone ${REPO}.git
cd capture-manager
dotnet run --project src/Presentation/CodescoveryCaptureManager.App`

export const CONTENT: Record<Language, Content> = { en, pt }
export const LANGUAGES: Language[] = ['en', 'pt']

/** Language for a first visit: the browser's, when it is Portuguese; English otherwise. */
export function detectLanguage(browserLanguage: string | undefined): Language {
  return browserLanguage?.toLowerCase().startsWith('pt') ? 'pt' : 'en'
}

export function isLanguage(value: string | null): value is Language {
  return value === 'en' || value === 'pt'
}
