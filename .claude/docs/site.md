# Product site (`site/`)

Public landing page for Capture Manager, published to GitHub Pages. Address chosen by the owner on 2026-12-06: `https://cm.site.andradev.io/` (first asked for `cm.andradev.io`, then changed). Live since 2026-12-06: DNS record created by the owner (DNS only, not proxied), custom domain set on Pages, GitHub certificate issued in about a minute, HTTPS enforcement on. `https://andradev-io.github.io/capture-manager/` redirects there.

## Stack
React 19 + MUI 9 + Emotion + Vite 8, TypeScript, no Tailwind. This is the "React/MUI+Emotion (Dev)" profile of the andradev.io design system, the same as the sibling sites `arcade.nvim.andradev.io` and `envmgr.cli.andradev.io`; the scaffolding (tsconfig, eslint, vite config, `main.tsx`, `CodeBlock`, `useClipboard`, the Pages workflow) was copied from the envmgr site. The owner delegated the stack choice; this one was taken because the requested visual identity is literally this theme file.

It is separate from `src/Web` (the viewer page the desktop app serves): different audience, different build, nothing shared.

## Identity
- `src/theme.ts`: the family theme (JetBrains Mono everywhere, ground `#121212`, paper `#222222`, thin borders, no shadows, uppercase 800 headlines, pill buttons, radius 10) with one change: accent green `#8DC63F` instead of the family's olive `#b4b96b` (owner's choice). Light scheme uses `#47700f` for text and outlines, because the accent is too pale on white.
- `FRAME` colours: frames that show the app or a recording stay dark in both schemes.
- No eyebrow labels above headings. Section spacing: more above a heading than below.

## Structure (one page, anchors)
`TopBar` (the app icon, `public/favicon.svg`, a copy of the app's `Assets/icon.svg`, then the wordmark; section links with a current-section pill on desktop, EN/PT, GitHub, theme; no section links below `md`) -> `Hero` (headline, download + GitHub, version line, then `Simulator`) -> `How` (three steps) -> `States` (three real captures of the installed app: Live, Standby, Paused) -> `Features` (two recorded behaviours with their GIF at full width, then a two-column list) -> `Tour` ("Inside the app": window picker, save-profile dialog, clean view, settings; real captures beside their copy, alternating sides) -> `WebViewer` (GIF, facts, measured delay table with its limits) -> `Invite` (added 2026-12-05: share by link, marked as a preview (the note said "not in a stable release yet", then from 2026-12-08 the pre-release v1.0.0-rc1; it now says Invite ships since v1.0.0, the first stable release), no download or call to action; short neutral SIPSorcery licence notice linking `THIRD-PARTY-NOTICES.md`, the clause is not quoted on the site; a content test fails if the release number changes without revisiting the text) -> `Privacy` (paper tiles, each statement led by "Never") -> `Install` (download, first call, requirements, OBS, from source) -> `Faq` -> `Footer`.

`Simulator` is the page's thesis: three demo windows (two picked), clicking one changes the "what your audience sees" frame the way the app does (Live / Standby / Paused), with a pause button. It plays by itself until the visitor touches it, and not at all with `prefers-reduced-motion`. The demo windows are drawn in HTML (`DemoScreens.tsx`, sizes in container units) from `content/demo.ts`; they are the same three windows as in the recordings. The stage stacks every possible content (both demo screens, Standby, Paused) in one grid cell and shows one (`Layer`), so its height is that of the tallest and switching never moves the page below it (fixed 2026-12-07; before, each state had its own height).

## Content
- Install section, block "With a package manager" (2026-12-14, owner's request: the stores were buried in a paragraph): one block per entry of `PACKAGE_MANAGERS` in `site/src/content/index.ts` (name, command in a `CodeBlock` with the copy button), with an optional status label in the warning colour and a note from `install.packages` in `en.ts` / `pt.ts`. While a store has not approved the package the status says so ("Under moderation", "Not available yet"); on approval delete that `status` (and for Chocolatey the `--version` part of the command) and rewrite the note. Chocolatey done 2026-12-15 after its approval: no status, command `choco install capture-manager`, note says it was approved; winget unchanged. Checked in the browser at 1280 px (two columns) and for console errors; the phone layout was not looked at.
- Install section carries a "Code signing policy" line (links `CODE_SIGNING.md`, says downloads are signed since v1.0.0; updated 2026-12-14, with `CODE_SIGNING.md` itself); footer links "Code signing policy" and "Privacy" (`LINKS.codeSigning`, `LINKS.privacy`, built from `REPO`); Privacy section has an item on the update check and its off switch (added 2026-12-07).
- Support link (2026-12-17, owner's request): one line under the footer links, a short note (free and open source, a coffee helps) then the link "Buy me a coffee" / "Me pague um café" to `SUPPORT_URL` (`https://buymeacoffee.com/andradev.io`, in `index.ts`; copy `footer.supportNote` and `footer.support`). Plain text link in the existing colours: no button image, script or widget from the host. The READMEs carry the same link in a "Support" / "Apoie" section before the licence.
- All copy is in `src/content/`: `en.ts`, `pt.ts` (same shape, typed by `types.ts`), shared constants and links in `index.ts` (`RELEASE`, `REPO`, download links), demo data in `demo.ts`. Components take text only from `useLanguage()` (`src/i18n.tsx`).
- Language: `?lang=en|pt`, then the stored choice, then the browser language (Portuguese browsers get Portuguese). `<html lang>`, title and description follow.
- Media comes from `docs/images` (the READMEs use the same files); `scripts/copy-media.mjs` copies it to `public/media` before `dev` and `build`. Each language uses its own GIF (captions are in the picture). Every GIF has a PNG of the same name: `Shot` serves it instead of the loop to visitors who prefer reduced motion, and every picture links to its file at full size. `app-live.png`, `app-standby.png`, `app-paused.png` are the app window alone; `picker.png`, `profile-save.png`, `app-clean-view.png`, `settings-general.png`, `settings-focus.png` come from the recorder's `tour` scene.
- JetBrains Mono is self-hosted (`@fontsource-variable/jetbrains-mono`): the page makes no request to a font host.
- **Update `RELEASE` in `src/content/index.ts` with each release.** Download buttons use `releases/latest/download/<asset>`, so they follow the newest release by themselves. GitHub's "latest" ignores prereleases, so the buttons always lead to the newest stable release (`v1.0.0` since 2026-12-14; during the rc period they answered 404, release-and-distribution.md "Release candidates"); do not point them at an rc.
- Claims on the page must stay true to `PRODUCT.md` "Evidence on Hand": no testimonials, counts or comparisons; the latency numbers carry their one-machine caveat.

## Commands (run in `site/`)
```bash
npm install
npm run dev        # Vite dev server
npm run lint && npm run typecheck && npm test
npm run build      # dist/
npm run preview
```
`content.test.ts`: both languages have the same structure, no empty string, every recording and its still exist in `docs/images` in their own language, the three app captures exist, links are https and under the repository.

## Publishing
`.github/workflows/pages.yml`: on a push to `main` touching `site/**`, `docs/images/**` or the workflow, it lints, type-checks, tests, builds and deploys `site/dist` to GitHub Pages. Vite `base: './'` keeps asset URLs relative, so the build works under a custom domain or under `/capture-manager/`.

One-time steps only the owner can do:
1. Repository Settings > Pages > Source = **GitHub Actions**.
2. For `cm.site.andradev.io`: a DNS `CNAME` record `cm.site` -> `andradev-io.github.io` in the `andradev.io` zone (owner, Cloudflare), then the custom domain on the repository's Pages settings (`gh api -X PUT repos/andradev-io/capture-manager/pages -f cname=cm.site.andradev.io`). Set the domain only after the record resolves: with the domain set, the `github.io` address redirects to it. With the Actions build type the setting decides the address; `site/public/CNAME` only mirrors it. `cm.andradev.io` already has a proxied Cloudflare record pointing at GitHub Pages (seen 2026-12-06, answers GitHub's 404); it was set on Pages for a few minutes on 2026-12-06 and removed.
3. If the address ends up different, update `og:url`, `og:image` and the canonical link in `site/index.html`.

## Not verified
- Recordings and captures were made on a machine where port 47800 was reserved, so the app was on its fallback port; any web viewer address visible in them is that one, not the usual 47800.
- The build was reviewed by an independent finish reviewer; see decisions.md for the outcome.
- The Pages workflow has never run, and nothing is published yet.
- Real phones and Safari / Firefox (checked in an embedded Chromium at 1440 and 390 px wide).
- (Closed 2026-12-14) The download links against a real release: `releases/latest/download/andradev-io.capture-manager-win-Setup.exe` and `-Portable.zip` answer 200 since v1.0.0 was published (checked with `curl -L -I`). The copy was updated the same day: Invite preview note ("ships since v1.0.0", still a preview), install note (store packages submitted, waiting for review; installer signed, new certificate) and the signing line. Revisit the install note in `en.ts` / `pt.ts` when Chocolatey approves and winget merges the package (Chocolatey part done 2026-12-15). Not checked: the deployed page after the Pages workflow ran.
