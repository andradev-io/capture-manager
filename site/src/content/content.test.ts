import { existsSync } from 'node:fs'
import { dirname, resolve } from 'node:path'
import { fileURLToPath } from 'node:url'
import { describe, expect, it } from 'vitest'
import { CONTENT, LINKS, PACKAGE_MANAGERS, RELEASE, REPO, SUPPORT_BUTTON_IMAGE, SUPPORT_URL, detectLanguage, isLanguage } from './index'
import type { Content } from './types'

const media = resolve(dirname(fileURLToPath(import.meta.url)), '../../../docs/images')

function shape(value: unknown): unknown {
  if (Array.isArray(value)) return value.map(shape)
  if (value !== null && typeof value === 'object')
    return Object.fromEntries(Object.entries(value).map(([key, inner]) => [key, shape(inner)]))
  return typeof value
}

function mediaOf(content: Content): string[] {
  return [...content.features.rows.map((row) => row.media), content.viewer.media]
}

describe('content', () => {
  it('both languages have the same structure', () => {
    expect(shape(CONTENT.pt)).toEqual(shape(CONTENT.en))
  })

  it('no string is left empty', () => {
    for (const content of Object.values(CONTENT)) expect(JSON.stringify(content)).not.toMatch(/:""/)
  })

  it('every recording is a committed file in docs/images, in its own language', () => {
    for (const [language, content] of Object.entries(CONTENT)) {
      for (const file of mediaOf(content)) {
        expect(existsSync(resolve(media, file)), file).toBe(true)
        const still = file.replace(/\.gif$/, '.png')
        expect(existsSync(resolve(media, still)), still).toBe(true)
        expect(file).toContain(`.${language}.`)
      }
    }
  })

  it('every app capture named by the states section exists', () => {
    for (const content of Object.values(CONTENT))
      for (const item of content.states.items) expect(existsSync(resolve(media, `app-${item.id}.png`)), item.id).toBe(true)
  })

  it('every capture in the tour exists and has its own description', () => {
    for (const content of Object.values(CONTENT))
      for (const row of content.tour.rows) {
        expect(row.alt.length).toBe(row.media.length)
        for (const file of row.media) expect(existsSync(resolve(media, file)), file).toBe(true)
      }
  })

  it('links are https and point at the repository', () => {
    for (const link of [LINKS.installer, LINKS.portable, LINKS.releases, LINKS.issues, LINKS.license, LINKS.thirdPartyNotices]) {
      expect(link.startsWith(`${REPO}/`)).toBe(true)
      expect(link.startsWith('https://')).toBe(true)
    }
  })

  it('Invite is marked as a preview and names the release it ships in, in both languages', () => {
    for (const content of Object.values(CONTENT)) {
      const { previewLabel, previewTitle, previewBody } = content.invite
      expect(previewLabel.length).toBeGreaterThan(0)
      expect(previewTitle.length).toBeGreaterThan(0)
      expect(previewBody).toContain(RELEASE)
    }
  })

  it('every package manager has a command and a note in both languages', () => {
    for (const { id, command } of PACKAGE_MANAGERS) {
      expect(command).toContain('capture-manager')
      for (const content of Object.values(CONTENT)) {
        expect(content.install.packages[id].note.length).toBeGreaterThan(0)
      }
    }
  })

  it('Chocolatey is approved: plain command, no status, no moderation warning', () => {
    const chocolatey = PACKAGE_MANAGERS.find(({ id }) => id === 'chocolatey')
    expect(chocolatey?.command).toBe('choco install capture-manager')
    for (const content of Object.values(CONTENT)) {
      const { status, note } = content.install.packages.chocolatey
      expect(status).toBeUndefined()
      expect(note).not.toMatch(/moderat/i)
    }
  })

  it('Invite offers no download and no call to action', () => {
    for (const content of Object.values(CONTENT)) {
      const text = JSON.stringify(content.invite).toLowerCase()
      expect(text).not.toMatch(/https?:|\binstall|\binstale|\bbaixe|\bdownload the|\bget it/)
    }
  })

  it('the Invite licence notice states the facts without quoting or judging the clause', () => {
    expect(LINKS.thirdPartyNotices.endsWith('/THIRD-PARTY-NOTICES.md')).toBe(true)
    for (const content of Object.values(CONTENT)) {
      const notice = `${content.invite.licenceBody} ${content.invite.licenceLink}`
      expect(notice).toContain('SIPSorcery')
      expect(notice).toContain('BSD-3-Clause')
      expect(notice).toContain('THIRD-PARTY-NOTICES.md')
      expect(JSON.stringify(content)).not.toMatch(/apartheid|Israel|Palestin|BDS|boycott/i)
    }
  })

  it('Invite tells that viewers and presenter see each other’s public IP address', () => {
    expect(CONTENT.en.invite.bullets.join(' ')).toMatch(/public IP address/)
    expect(CONTENT.pt.invite.bullets.join(' ')).toMatch(/IP público/)
  })

  it('the support link is the Buy me a coffee page and is labelled in both languages', () => {
    expect(SUPPORT_URL).toBe('https://buymeacoffee.com/andradev.io')
    for (const content of Object.values(CONTENT)) {
      expect(content.footer.support.length).toBeGreaterThan(0)
      expect(content.footer.supportNote.length).toBeGreaterThan(0)
    }
  })

  it('the hero support line and button: the official image from the Buy me a coffee CDN, named in both languages', () => {
    const image = new URL(SUPPORT_BUTTON_IMAGE)
    expect(image.protocol).toBe('https:')
    expect(image.hostname).toBe('cdn.buymeacoffee.com')
    for (const content of Object.values(CONTENT)) {
      expect(content.hero.support).toMatch(/^Buy me a coffee/)
      expect(content.hero.supportNote.length).toBeGreaterThan(0)
    }
  })

  it('detects Portuguese browsers, defaults to English', () => {
    expect(detectLanguage('pt-BR')).toBe('pt')
    expect(detectLanguage('pt')).toBe('pt')
    expect(detectLanguage('en-US')).toBe('en')
    expect(detectLanguage(undefined)).toBe('en')
    expect(isLanguage('pt')).toBe(true)
    expect(isLanguage('fr')).toBe(false)
    expect(isLanguage(null)).toBe(false)
  })
})
