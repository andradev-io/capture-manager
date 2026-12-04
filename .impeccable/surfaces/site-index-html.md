---
version: 1
slug: "site-index-html"
primary_target: "site/index.html"
related_targets: []
---

# Landing site (`site/`)

Scope: public product site on GitHub Pages (planned address cm.andradev.io), single page with anchors, English and Portuguese. Mode: Persuade.

Audience and job: a professional who presents in work meetings wants to know in seconds what this does, trust it with their privacy, and download it. Action: download the Windows installer from the latest release. Proof on hand: the product's own recordings in `docs/images`, the behaviour reproduced live in the hero, one-machine latency measurements. No testimonials or usage numbers exist.

Constraints: visual identity of arcade.nvim.andradev.io and andradev.io (same theme as the envmgr site), accent green #8DC63F, design-philosophy landing rules, copy separated from components, signature "Capture Manager by andradev.io". Build path this session: code-led (image generation had no credits); the approved sketch is `.impeccable/mocks/decision/simulator.html`.

Unresolved: final address (cm.andradev.io or app.andradev.io/capture-manager), repository move to andradev.io, logo.

## Direction contract

THESIS: The page explains the product by being it. The first screen is a working miniature: focus a window, see what the audience sees. It refuses the screenshot-in-a-frame hero that only claims the behaviour.

OWN-WORLD: andradev.io tool family. Ground #121212, paper #222222, hairline borders instead of shadows, JetBrains Mono for everything, uppercase 800 headlines, pill buttons, radius 10. One accent, green #8DC63F, used for the focused window, the Live state, the primary action and key words. Demo windows keep their own bright made-up content; frames that show the app stay dark in both themes.

STORY: The visitor sees three windows, two picked. Clicking the private chat blanks the shared view: nothing unpicked is shown. They believe it because they just did it, then read how it works, what else it does, what it never captures, and download.

FIRST VIEWPORT: Sticky top bar (wordmark, section links, EN/PT, GitHub, theme). Left, the headline "Share one window. Keep switching apps." in two colours across three lines; right, the lede, the primary "Download for Windows" and secondary "View on GitHub", and a version line. Below, full width: a 330px column "Your desktop" with three clickable window rows and, filling the rest, the "What your audience sees" frame with the app's status pill.

FORM: Interactive demonstration hero, index 3 of 7 on the ordered list; seed:437f62a3194f5b89.

FINISH: unreviewed and undocumented is unfinished; this build ends with the finish review, the verdict, DESIGN.md, and every shipping raster carrying its provenance
