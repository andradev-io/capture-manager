# Product

<!-- impeccable:product-schema 1 -->

## Platform

web

## Stack

- Web viewer (exists): React 18 + TypeScript + Vite in `src/Web/CaptureManager.Web`, built by the desktop app's build and served by the app itself at `http://127.0.0.1:47800/`.
- Product site (`site/`): delegated to the agent, which chose React 19 + MUI 9 + Emotion + Vite 8, the stack of the sibling andradev.io tool sites whose theme the owner asked to keep. Published with GitHub Pages; address `cm.site.andradev.io` (owner, live 2026-12-06).

## Users

Primary: a professional presenting in a work meeting (Teams, Meet, Zoom). They share their screen while moving between a few programs, and they do not want the chat, the inbox, another browser tab or a notification to be seen by the people in the call. They set the tool up once before the meeting and then need to forget it is there.

Also served, not the priority: live streamers using OBS or similar tools. The same mechanism works for them, and the README documents the OBS setup.

## Product Purpose

Capture Manager lets someone share one window instead of the whole screen and still switch between programs. The user picks the windows they are willing to show; the app displays, inside its own single window, only the picked window that currently has focus. The meeting tool shares that one window.

Success: the presenter works normally, the audience sees each picked window as it gets focus, and nothing that was not picked is ever shown.

## Positioning

Sharing a single window in a meeting tool locks the audience to that window; sharing the screen shows everything. Capture Manager sits between the two: one shared window whose content follows the presenter's focus, limited to a list the presenter chose in advance. Windows outside that list are not captured at all, so they cannot leak by mistake.

## Operating Context

- Windows desktop, during a live call or stream. The presenter's attention is on the meeting, not on this tool.
- Setup happens before sharing: pick windows from a list with thumbnails, or apply a saved profile (rules by program and title).
- During the call the app is expected to stay out of the way: it can run from the tray, its own bars can be hidden ("clean view"), and it can move to its own virtual desktop.
- Two ways to share: the desktop app's window, or the web viewer page in a browser tab on the same computer (the shown window is streamed to it as H.264 over a loopback connection).
- A panic control exists: pause (button, tray, global hotkey `Ctrl+Alt+P`) hides everything at once, whatever has focus.
- When an unpicked window has focus the audience sees, by the presenter's choice, a message, the last picked window, or one fixed window.

## Capabilities and Constraints

- Windows only (Windows 10 version 2004 or later, 64-bit). The desktop app is WPF and is outside the scope of web design work; it matters here as the product the web surfaces describe and mirror.
- The web viewer is a viewer, not a controller: which windows are shared is chosen only in the desktop app. It works in recent Chrome and Edge (WebCodecs), on the same computer only (`127.0.0.1`).
- The web viewer page is seen by the audience when the presenter shares that tab. Anything on it that is not the picture is visible to them unless "Output only" is on.
- Privacy rules that hold across the product: only picked windows are captured; the web viewer listens on loopback; logs record program names and window handles, never window titles; a pre-filled issue report carries app version and environment only.
- The app's interface is in English only. User documentation exists in English and Brazilian Portuguese (`README.md`, `README.pt-BR.md`).
- Free and open source, MIT license. Self-contained installer, portable zip, self-update. The first stable release, v1.0.0, was published on GitHub on 2026-12-14, code-signed (Certum Open Source Code Signing certificate, valid until 2027-12-09). Before it came the pre-releases v1.0.0-rc1 (2026-12-08, unsigned) and v1.0.0-rc3 (2026-12-14, signed); v2.0.0 was withdrawn with the rename on 2026-12-07. The certificate is new, so the browser or Windows SmartScreen may still warn about the download until it builds reputation. Chocolatey package `capture-manager` approved on 2026-12-15; the winget package was submitted on 2026-12-14 and waits for review.
- Terminology in use: "picked" / "selected" windows, "focus", "Live", "Standby" (picked windows exist, none focused), "Paused" (the user's pause), "Waiting" (profile active, window not open yet), "profile", "web viewer", "clean view", "Output only".

Undecided:
- Whether the current logo stays.
- Final address of the product site.

## Brand Commitments

- Product name: **Capture Manager**. Fixed.
- Signature: **Capture Manager by andradev.io**. andradev.io is the owner of the project. Repository `andradev-io/capture-manager`, publisher "andradev.io", machine and package id `andradev-io.capture-manager` (winget; Chocolatey `capture-manager`), code namespaces `CaptureManager.*` (renamed from the old brand on 2026-12-07, clean break).
- Brand color: green `#8DC63F`. Fixed.
- Logo: a monogram "C" holding a window (`src/Presentation/CaptureManager.App/Assets/icon.svg`) is in use in the app, the installer and the web viewer. The owner did not mark it as fixed; treat it as current, not as a commitment.

## Evidence on Hand

- Animations of the real product in `docs/images` (English and Portuguese): focus following (`focus.*.gif`), pause (`pause.*.gif`), web viewer (`web.*.gif`). Recorded by `.claude/scripts/demo-recorder` from demo windows with made-up content.
- User documentation: `README.md`, `README.pt-BR.md`.
- Public release with installer and portable zip: the stable `v1.0.0` on GitHub since 2026-12-14, code-signed (`v2.0.0` was withdrawn with the rename).
- Measured on one machine (RTX 5060 Ti, 164 Hz display; method and limits in `.claude/docs/stream-testing.md`): web viewer delay from window paint to decoded frame, median 12 ms at 720p, 14 to 16 ms at 1080p, 19 ms for a 4K window; 82 to 84 frames per second; three simultaneous viewers without decode errors. These are one-machine numbers with trivial picture content, not a general performance claim.

Not available, and not to be invented: testimonials, user or download counts, customer names, press, comparisons measured against other products, security audits or certifications, a published roadmap, pricing (the product is free).

## Product Principles

1. **Nothing unpicked is ever shown.** When in doubt between continuity and privacy, privacy wins (a window whose title stops matching is released; pause overrides every "keep showing" option).
2. **Set up before the call, invisible during it.** Anything the presenter must do while presenting is a cost; state should be readable at a glance and controls reachable without looking for them.
3. **The audience sees this too.** The app window and the web viewer page are themselves on screen for viewers; every element on them is either the picture or something that can be hidden.
4. **Say what is true about the state.** Live, Standby, Paused and Waiting mean different things and are named differently; an unavailable feature says why.
5. **No claim without evidence.** Product pages and documentation state what was measured or tested and where the limits are.
