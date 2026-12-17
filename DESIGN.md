---
name: Capture Manager
description: Product site of Capture Manager by andradev.io, in the andradev.io tool-family look with a green accent.
colors:
  accent: "#8dc63f"
  accent-pressed: "#6fa82e"
  accent-ink: "#47700f"
  accent-ink-pressed: "#35540b"
  ground: "#121212"
  paper: "#222222"
  ink: "#f5f5f5"
  ink-muted: "#a7a9a3"
  hairline: "rgba(245,245,245,0.12)"
  light-ground: "#ffffff"
  light-ink: "#222222"
  light-ink-muted: "#5f6368"
  light-hairline: "rgba(34,34,34,0.14)"
  frame-bg: "#101010"
  frame-bar: "#181818"
  frame-border: "#2a2a2a"
  frame-ink: "#f5f5f5"
  frame-muted: "#9a9a9a"
  state-standby: "#e5a530"
  state-paused: "#ff4d4d"
typography:
  display:
    fontFamily: "'JetBrains Mono Variable', 'JetBrains Mono', Consolas, monospace"
    fontSize: "56px"
    fontWeight: 800
    lineHeight: 1.05
    letterSpacing: "-0.01em"
  headline:
    fontFamily: "'JetBrains Mono Variable', 'JetBrains Mono', Consolas, monospace"
    fontSize: "32px"
    fontWeight: 800
    lineHeight: 1.1
    letterSpacing: "-0.01em"
  title:
    fontFamily: "'JetBrains Mono Variable', 'JetBrains Mono', Consolas, monospace"
    fontSize: "19px"
    fontWeight: 700
    lineHeight: 1.15
  statement:
    fontFamily: "'JetBrains Mono Variable', 'JetBrains Mono', Consolas, monospace"
    fontSize: "18px"
    fontWeight: 800
    lineHeight: 1.25
  body:
    fontFamily: "'JetBrains Mono Variable', 'JetBrains Mono', Consolas, monospace"
    fontSize: "14.5px"
    fontWeight: 400
    lineHeight: 1.5
  lede:
    fontFamily: "'JetBrains Mono Variable', 'JetBrains Mono', Consolas, monospace"
    fontSize: "15px"
    fontWeight: 400
    lineHeight: 1.5
  button:
    fontFamily: "'JetBrains Mono Variable', 'JetBrains Mono', Consolas, monospace"
    fontSize: "14px"
    fontWeight: 600
  label:
    fontFamily: "'JetBrains Mono Variable', 'JetBrains Mono', Consolas, monospace"
    fontSize: "12px"
    fontWeight: 700
    letterSpacing: "0.1em"
  caption:
    fontFamily: "'JetBrains Mono Variable', 'JetBrains Mono', Consolas, monospace"
    fontSize: "12.5px"
    fontWeight: 400
    lineHeight: 1.5
rounded:
  surface: "10px"
  pill: "999px"
spacing:
  unit: "8px"
  gutter: "16px"
  gutter-wide: "24px"
  block: "32px"
  section-compact: "56px"
  section: "80px"
components:
  button-primary:
    backgroundColor: "{colors.accent}"
    textColor: "{colors.ground}"
    typography: "{typography.button}"
    rounded: "{rounded.pill}"
    padding: "6px 18px"
  button-primary-hover:
    backgroundColor: "{colors.accent-pressed}"
  button-primary-light:
    backgroundColor: "{colors.accent-ink}"
    textColor: "{colors.light-ground}"
    rounded: "{rounded.pill}"
    padding: "6px 18px"
  button-primary-light-hover:
    backgroundColor: "{colors.accent-ink-pressed}"
  button-outlined:
    textColor: "{colors.ink}"
    typography: "{typography.button}"
    rounded: "{rounded.pill}"
    padding: "5px 18px"
  nav-link:
    textColor: "{colors.ink}"
    typography: "{typography.button}"
    rounded: "{rounded.pill}"
  nav-link-active:
    textColor: "{colors.accent}"
    rounded: "{rounded.pill}"
  card:
    backgroundColor: "{colors.paper}"
    textColor: "{colors.ink}"
    rounded: "{rounded.surface}"
    padding: "24px"
  code-block:
    backgroundColor: "{colors.paper}"
    textColor: "{colors.ink}"
    rounded: "{rounded.surface}"
    padding: "16px"
  app-frame:
    backgroundColor: "{colors.frame-bg}"
    textColor: "{colors.frame-ink}"
    rounded: "{rounded.surface}"
  app-frame-bar:
    backgroundColor: "{colors.frame-bar}"
    textColor: "{colors.frame-ink}"
    height: "42px"
  window-row:
    backgroundColor: "{colors.paper}"
    textColor: "{colors.ink}"
    rounded: "{rounded.surface}"
    padding: "12px"
  status-pill:
    textColor: "{colors.frame-ink}"
    rounded: "{rounded.pill}"
    padding: "0 10px"
---

# Design System: Capture Manager

Scope: the product site in `site/` (React 19, MUI 9, Emotion, Vite). Tokens live in `site/src/theme.ts`; browser-level surfaces (selection, scrollbar, focus outline) in `site/src/index.css`. The in-app web viewer page in `src/Web/CaptureManager.Web` is a different surface with its own tokens (plain CSS, Segoe UI, `src/styles.css`) and does not follow this document.

## Overview

**Creative North Star: "The Terminal That Shows Its Work"**

The site belongs to the andradev.io tool family (arcade.nvim.andradev.io, envmgr.cli.andradev.io, andradev.io): one monospace face for everything, a near-black ground, flat surfaces separated by hairlines, loud uppercase headlines, pill-shaped controls. It reads like a well-kept terminal session, not like a marketing page. The one deliberate difference from the siblings is the accent: Capture Manager's green takes the place of the family olive.

The page explains the product by reproducing it. The first screen is a working miniature (pick a window, see what the audience sees), and everything below it is either the real app captured on screen or plain text that states what was measured. Decoration is absent: no gradients, no shadows, no illustration. The only bright, multi-coloured areas are the demo windows, because they stand for the presenter's own content.

Dark is the primary scheme; light is a full secondary scheme chosen with the toggle or the system setting. Frames that show the app or a recording stay dark in both.

**Key Characteristics:**
- JetBrains Mono for every role, served from the site itself.
- Flat: depth comes from a hairline border and a one-step tone change, never a shadow.
- One accent per project. Here it is green, and it means "picked, focused, live, do this".
- Uppercase weight-800 headlines; sentence-case weight-800 statements; small quiet body text.
- Pills for controls and status, 10px corners for surfaces, nothing else.
- Real captures and a live demonstration instead of claims.

## Colors

A two-tone neutral world with a single green; three more hues exist only as state indicators that mirror the app.

### Primary
- **Capture Green** (`accent`): on the dark scheme, the primary button fill, the coloured half of the hero headline, the wordmark suffix, the active nav link, step numerals, list markers, the "picked" pill and the focused-window outline. Also the text-selection background and the Live dot in both schemes.
- **Pressed Green** (`accent-pressed`): hover state of the filled button on dark.
- **Deep Leaf** (`accent-ink`): the same roles on the light scheme, where Capture Green is too pale on white for text, outlines and fills. White text sits on it.
- **Deep Leaf Pressed** (`accent-ink-pressed`): hover of the filled button on light.

### Neutral
- **Ground** (`ground`): page background and sticky top bar on dark; also the text colour on a Capture Green fill.
- **Paper** (`paper`): the one raised tone on dark: cards, code blocks, window rows. On light it is the body text colour.
- **Ink** / **Muted Ink** (`ink`, `ink-muted`): primary and secondary text on dark. Ledes, body copy and footnotes use Muted Ink; headings and labels of things use Ink.
- **Hairline** (`hairline`, `light-hairline`): every border and rule. Never a solid grey.
- **Light Ground**, **Light Ink**, **Light Muted Ink**: the light scheme. Ground and paper are both white there, so surfaces are told apart by the hairline alone.
- **Frame set** (`frame-bg`, `frame-bar`, `frame-border`, `frame-ink`, `frame-muted`): a fixed dark palette for anything that depicts the app window or holds a recording. It does not change with the scheme.

### State indicators
- **Standby Amber** (`state-standby`) and **Paused Red** (`state-paused`), with Capture Green for Live: 7 to 9px dots beside a state name, inside the app frame's status pill and in the states section. They are the app's own state colours.

### Named Rules
**The One Accent Rule.** A project in this family has exactly one accent. Capture Manager's is green; no second brand colour, tint or gradient is added. Amber and red are state dots, never text, fills or decoration.

**The Dark Frame Rule.** A frame that shows the app or a recording uses the frame set in both schemes. A light page still shows a dark app.

**The Demo Content Rule.** The blues, greens, pastels and violet inside demo windows are the made-up content of those windows, not palette. They never leave a demo window.

## Typography

**Display, Body and Label Font:** JetBrains Mono Variable (with JetBrains Mono, Consolas, monospace), bundled with the site; no request to a font host.

**Character:** one monospace voice at every size. Hierarchy comes from weight, case and colour, not from a second family.

### Hierarchy
- **Display** (800, uppercase, 56px desktop / 46px tablet / 34px phone, line-height 1.05, -0.01em, balanced wrap): the hero headline only. Its second sentence is set in the accent.
- **Headline** (800, uppercase, 32px / 26px phone, line-height 1.1, -0.01em): one per section, sitting directly on the page with nothing above it.
- **Title** (700, uppercase, 18 to 22px, line-height 1.15): sub-blocks inside a section (a step, a feature, an install block).
- **Statement** (800, sentence case, 18 to 20px, line-height 1.25): a claim that is read as a sentence: the "Never ..." cards and the state names. The first word may take the accent.
- **Term** (700, sentence case, 15.5 to 16px): the term of a definition list or a question.
- **Lede** (400, 15 to 16px, Muted Ink, max 46ch in the hero, 68ch under a headline).
- **Body** (400, 14.5px, line-height 1.5, Muted Ink, max about 70ch).
- **Button** (600, 14px, sentence case).
- **Label** (700, 12px, uppercase, 0.1em, Muted Ink): names a panel of the interactive demonstration ("Your desktop", "What your audience sees"). It labels a region, never a heading.
- **Caption** (400 to 600, 12 to 13.5px): version line, table column heads, footnotes, the frame's status line. Figures use tabular numerals.

### Named Rules
**The Bare Heading Rule.** No eyebrow or kicker above a heading. A section opens with its headline; an optional lede follows below.

**The Case Rule.** Uppercase belongs to h1 to h4 and to the panel label. Buttons, nav links, statements, terms and body stay in sentence case.

## Layout

A single centred column, 1100px at most, with 16px side gutters on phones and 24px from 600px up. The top bar and footer use the same column and are bounded by a hairline.

Sections stack with 80px above each headline on desktop (56px on phones) and 32px (24px) between the heading group and the content: more space above a heading than below it. Anchored sections leave 56px of scroll margin for the sticky bar.

Inside a section the grid is chosen by the content: three equal columns for the steps and the three states, two for definition lists, cards and install blocks, 1.2fr / 1fr for copy beside its bullet list, and 330px / 1fr for the demonstration (window list, then the audience frame). Recordings always take the full column width, because they hold a small desktop beside the app window. Everything collapses to one column below 900px, except the demonstration's window list, which becomes three equal tiles in a row with thumbnails hidden.

The hero is two columns aligned on their bottom edge (headline 1.25fr, lede and actions 1fr), followed by the demonstration across the full width. Under the release line sits a small support block: one caption in Muted Ink ("Liked it and want to support this project?") and the official Buy Me a Coffee button image at 36px high (yellow, the one colour on the page that is not ours, kept because it is the recognised mark), side by side with a 12px gap from 600px, stacked with 8px on phones, left-aligned with the release line. Lists that are not cards are separated by a top hairline and vertical padding, not by boxes.

Breakpoints are MUI's defaults: 600px and 900px.

## Elevation & Depth

None. Paper has zero elevation and no background image, buttons have elevation disabled, and no component declares a box shadow. Depth is a hairline border plus, on dark, the step from Ground to Paper. The sticky top bar is opaque Ground with a bottom hairline; it does not blur or cast.

### Named Rules
**The Hairline Rule.** A surface is separated by a 1px hairline, never by a shadow, glow or gradient.

## Shapes

Two radii. Surfaces (cards, code blocks, frames, window rows) have gently rounded 10px corners; controls and status marks (buttons, chips, pills) are full pills (999px). State dots are circles. Borders are always 1px; the single exception is the 2px accent outline that marks the focused window in the demonstration and the 2px focus outline for keyboard users. Frames clip their content (`overflow: hidden`) so a recording takes the frame's corners.

## Components

Controls are plain and exact: flat fills, thin outlines, quick colour changes, no movement on hover.

### Buttons
- **Shape:** pill (999px), 18px inline padding, weight 600, sentence case, no elevation.
- **Primary:** filled with the accent and Ground text on dark; Deep Leaf with white text on light. Carries a leading download icon. One per view: the installer download.
- **Outlined:** inherits the text colour, 1px outline in the same colour. The secondary action beside the primary (GitHub, portable zip).
- **Hover / Focus:** hover darkens the fill one step; keyboard focus shows a 2px outline offset by 2px.
- **Icon buttons:** bare 20px line icons (GitHub, theme, pause, copy) with an accessible name and, where the meaning is not obvious, a tooltip.

### Navigation
- Sticky top bar: lowercase wordmark `capture.manager` in weight 800 with the suffix in the accent, section links, an EN/PT toggle group, GitHub, theme toggle.
- Section links are small text buttons at 80% opacity; the section in view becomes an outlined accent pill and is marked `aria-current`.
- Below 900px the section links are hidden; the page is short enough to scroll and the rest of the bar stays.
- Footer: one wrapping row under a hairline, the signature "Capture Manager by andradev.io" in weight 700 at the left, quiet links at the right; below it one line of secondary text ending in the "Buy me a coffee" link in the primary text colour.

### Cards / Containers
- **Corner Style:** 10px.
- **Background:** Paper on dark, white on light.
- **Shadow Strategy:** none (see Elevation & Depth).
- **Border:** 1px hairline.
- **Internal Padding:** 24px (20px on phones).
- Used only where each item is a self-standing statement (the "Never ..." guarantees). Everything else is a hairline-separated list.

### Code block
Paper surface, hairline, 10px corners, 16px padding, 13.5px text at line-height 1.7, horizontal scroll, a copy icon button pinned top right that turns into a check when copied.

### App frame (signature)
The depiction of the app window: frame-bg body, a 42px frame-bar title row with the app name, the status pill and a pause control, a centred stage, and a one-line status footer that is announced politely to assistive technology. Dark in both schemes. Content entering the stage fades and rises 8px over 260ms on an ease-out curve; with reduced motion it simply swaps.

### Recording frame (signature)
A full-width link around a capture of the real app: frame border, 10px corners, dark fill, intrinsic size set so the page does not shift. It opens the file at full size, and serves the still PNG instead of the GIF when reduced motion is requested.

### Window row (signature)
A selectable row for one desktop window: thumbnail, window title in weight 700, an outlined pill saying picked (accent) or not picked (Muted Ink), and a "focused" mark with an accent dot. The focused row has an accent border plus a 2px accent outline; hover turns the border accent over 160ms.

### Status pill and state dot
An outlined pill inside the app frame holding a 7px dot and the state name. The same dot (9px) precedes a state name in running content. Green is Live, amber Standby, red Paused; the name is always written, colour is never the only signal.

### Data table
Plain table for measurements: caption as a Term, quiet right-aligned column heads, hairline between rows, values in weight 700 with tabular numerals, and a caption-size note stating the conditions and linking to the method.

### Imagery
Every raster on the site is a capture of the real app from `docs/images` (copied to `site/public/media` at build time), recorded by `.claude/scripts/demo-recorder` with demo windows that hold made-up content. No generated or stock imagery ships. Demo windows in the hero are drawn in HTML and sized in container units so they scale with their frame.

## Do's and Don'ts

### Do:
- **Do** use the accent for one meaning: picked, focused, live, or the primary action. On light, use Deep Leaf for text, outlines and fills.
- **Do** build dark first and check light second; keep app and recording frames dark in both.
- **Do** separate surfaces with a 1px hairline and, on dark, the Ground to Paper step.
- **Do** set headings in uppercase weight 800 or 700 and let the section start with its headline.
- **Do** keep every string in `site/src/content/*.ts`, in both languages; components only lay text out.
- **Do** show the product with real captures or the working demonstration, and state the conditions beside any number.
- **Do** honour reduced motion: stills instead of loops, no autoplay, no enter animation.
- **Do** write the state name next to every state dot.

### Don't:
- **Don't** add a second accent, a gradient or a tinted background. Amber and red are state dots only.
- **Don't** add shadows, glows or blur to any surface or to the sticky bar.
- **Don't** put an eyebrow or kicker above a heading.
- **Don't** introduce a second typeface, or a radius other than 10px and the pill.
- **Don't** write copy inside a component.
- **Don't** state anything without evidence: no testimonials, usage numbers, comparisons or performance claims beyond what PRODUCT.md lists under "Evidence on Hand".
- **Don't** ship generated or stock imagery, or let demo-window colours leak into the page.
- **Don't** apply this document to the in-app web viewer page; it is a separate surface.
