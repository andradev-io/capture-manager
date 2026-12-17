// All page copy and data lives in this folder so components stay presentational.
import { en } from './en'
import { pt } from './pt'
import type { Content, Language, PackageManagerId } from './types'

export type { Content, Language, PackageManagerId } from './types'

/** The release the page announces; update it with each release. */
export const RELEASE = '1.0.0'

export const REPO = 'https://github.com/andradev-io/capture-manager'
export const OWNER_URL = 'https://andradev.io/'
/** Where visitors can support the project (hero button, footer, READMEs). */
export const SUPPORT_URL = 'https://buymeacoffee.com/andradev.io'
/** Official Buy Me a Coffee button image (545 x 153 px), loaded from their CDN; the owner chose it on 2026-12-17. */
export const SUPPORT_BUTTON_IMAGE = 'https://cdn.buymeacoffee.com/buttons/v2/default-yellow.png'

const LATEST = `${REPO}/releases/latest/download`
export const LINKS = {
  installer: `${LATEST}/andradev-io.capture-manager-win-Setup.exe`,
  portable: `${LATEST}/andradev-io.capture-manager-win-Portable.zip`,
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

/** Package managers, in display order. While a package waits for its store's approval the page shows a status next to it (content `install.packages`); Chocolatey has none since its approval on 2026-12-15. */
export const PACKAGE_MANAGERS: { id: PackageManagerId; name: string; command: string }[] = [
  { id: 'chocolatey', name: 'Chocolatey', command: 'choco install capture-manager' },
  { id: 'winget', name: 'winget', command: 'winget install andradev-io.capture-manager' },
]

export const SOURCE_SNIPPET = `git clone ${REPO}.git
cd capture-manager
dotnet run --project src/Presentation/CaptureManager.App`

export const CONTENT: Record<Language, Content> = { en, pt }
export const LANGUAGES: Language[] = ['en', 'pt']

/** Language for a first visit: the browser's, when it is Portuguese; English otherwise. */
export function detectLanguage(browserLanguage: string | undefined): Language {
  return browserLanguage?.toLowerCase().startsWith('pt') ? 'pt' : 'en'
}

export function isLanguage(value: string | null): value is Language {
  return value === 'en' || value === 'pt'
}
