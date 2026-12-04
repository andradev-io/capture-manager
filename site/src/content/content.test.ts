import { existsSync } from 'node:fs'
import { dirname, resolve } from 'node:path'
import { fileURLToPath } from 'node:url'
import { describe, expect, it } from 'vitest'
import { CONTENT, LINKS, REPO, detectLanguage, isLanguage } from './index'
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
    for (const link of [LINKS.installer, LINKS.portable, LINKS.releases, LINKS.issues, LINKS.license]) {
      expect(link.startsWith(`${REPO}/`)).toBe(true)
      expect(link.startsWith('https://')).toBe(true)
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
