export type Language = 'en' | 'pt'

export interface Step {
  title: string
  body: string
}

export interface FeatureRowContent {
  id: string
  title: string
  body: string
  bullets: string[]
  /** File in docs/images (copied to public/media). Captions are part of the picture, so each language has its own. */
  media: string
  alt: string
}

export interface Item {
  title: string
  body: string
}

/** Every string on the page. One object per language, same shape (content.test.ts checks it). */
export type PackageManagerId = 'chocolatey' | 'winget'

export interface Content {
  meta: { title: string; description: string }
  nav: {
    sections: string
    how: string
    features: string
    viewer: string
    invite: string
    privacy: string
    install: string
    github: string
    toLight: string
    toDark: string
    language: string
  }
  /** `supportNote` is the line before the Buy Me a Coffee button under the release line; `support` is the button image's accessible name and starts with the English words the image shows. */
  hero: { titleA: string; titleB: string; lede: string; download: string; github: string; supportNote: string; support: string; note: string }
  sim: {
    desktop: string
    audience: string
    picked: string
    notPicked: string
    focused: string
    live: string
    standby: string
    paused: string
    pause: string
    resume: string
    standbyTitle: string
    standbyText: string
    pausedTitle: string
    pausedText: string
    showing: string
    nothing: string
  }
  how: { title: string; lede: string; steps: Step[] }
  states: { title: string; lede: string; items: { id: 'live' | 'standby' | 'paused'; name: string; body: string; alt: string }[] }
  features: { title: string; lede: string; rows: FeatureRowContent[]; moreTitle: string; more: Item[] }
  /** `media` are app captures in docs/images; `alt` has one text per file. */
  tour: { title: string; lede: string; rows: { id: string; title: string; body: string; media: string[]; alt: string[] }[] }
  viewer: {
    title: string
    body: string
    bullets: string[]
    media: string
    alt: string
    measuredTitle: string
    measuredNote: string
    columns: [string, string]
    rows: { label: string; value: string }[]
  }
  /** Preview of a feature that is still being built and tested: what it is, where it stands, the licence notice. */
  invite: {
    title: string
    lede: string
    previewLabel: string
    previewTitle: string
    previewBody: string
    bullets: string[]
    licenceTitle: string
    licenceBody: string
    licenceLink: string
  }
  /** `never` is the word every item title continues from ("Never" + "captures a window..."). */
  privacy: { title: string; lede: string; never: string; items: Item[] }
  install: {
    title: string
    lede: string
    download: string
    portable: string
    /** Shown under the download buttons: what Windows may ask about the signed installer. */
    signingNote: string
    packagesTitle: string
    packagesLede: string
    /** One block per package manager; the command itself is in `PACKAGE_MANAGERS`. `status` is set while a store has not approved the package. */
    packages: Record<PackageManagerId, { status?: string; note: string }>
    signing: string
    signingLink: string
    requirementsTitle: string
    requirements: string[]
    shareTitle: string
    shareSteps: string[]
    obsTitle: string
    obsBody: string
    sourceTitle: string
    sourceNote: string
  }
  faq: { title: string; items: { question: string; answer: string }[] }
  footer: { by: string; source: string; releases: string; issues: string; license: string; docs: string; signing: string; privacy: string; supportNote: string; support: string }
  copy: { copy: string; copied: string; enlarge: string; enlargeStill: string }
}
