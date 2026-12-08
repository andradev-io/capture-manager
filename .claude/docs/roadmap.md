# Roadmap

Larger work that is planned or under consideration. One row per item; the detail lives in the linked plan.
Bugs and gaps of what already exists are not here: see [known-issues.md](known-issues.md).

| Item | Status | Plan | Size (estimate, not measured) |
|------|--------|------|-------------------------------|
| macOS and Linux support | Proposed 2026-12-04, not decided, nothing started | [plans/cross-platform.md](../plans/cross-platform.md) | 13 to 25 weeks of one person for Windows core split, shared UI, macOS and Linux X11; Wayland on top, size unknown |
| Remote share: "invite people to watch" by link, without a meeting tool | Built 2026-12-05 on branch `feat/remote-invite` (parts A, C, E, F, policy switch, "could not connect" message): not merged, not released, hand-shake Worker not deployed. Tested live on one machine only, through two fix rounds; open findings in known-issues (Invite section). Remaining: remote encoding profile (B), relay decision (D), deployment, checks on more networks and devices, trial with real people; SIPSorcery licence kept and disclosed (decided 2026-12-05) | [plans/remote-invite.md](../plans/remote-invite.md), design [plans/remote-invite-design.md](../plans/remote-invite-design.md); as built [invite.md](invite.md), [invite-worker.md](invite-worker.md); evidence [remote-share-poc.md](remote-share-poc.md) | remaining: part B 3 to 5 days, checks 1 to 2 days, deploy and trial open (estimates from the plan) |
| Share the shown window's sound (Invite first, local web viewer later) | Planned 2026-12-08, after v1.0.0 (candidate for 1.1), no date; nothing built. Proof of concept (phase 0) first | [plans/window-audio.md](../plans/window-audio.md) | not estimated before phase 0 |

## macOS and Linux support, in short
- Not a port: window list, focus events, capture, drawing, video encoding, hotkey and tray are Windows APIs and are written again per system. Profiles, the bridge, the web viewer and the site carry over.
- Order proposed: proofs on each system (go / no-go), split a neutral core out on Windows, one UI, macOS, Linux X11, then Wayland.
- Wayland withholds the window list and focus events from ordinary apps, so following the focus between picked windows is only partly possible there.
- Needs from the owner before it can start: the decision to do it, a Mac and an Apple Developer account, a Linux test machine.
- Open decisions (shared UI or one per system, supported Linux desktops, cheaper macOS-only alternative): listed at the end of the plan.

## Invite (watch my window by link), in short
- Presenter presses Invite, gets a link; each viewer is approved by hand; picture goes peer to peer, encrypted end to end.
- Not a meeting tool, off until used, no way around a network that blocks it; a policy switch removes it.
- Built and tested live on one machine through two fix rounds (local Worker, real app, headless Edge); not in a release. Open findings: known-issues.md, Invite section. Until the Worker is deployed the app says "not set up".
- Remaining: remote encoding profile, relay decision, checks on other networks and devices, trial with real people.
- Needs from the owner: a Cloudflare account and DNS for the hand-shake service (deploy steps in invite-worker.md), the choice of STUN server, network tests with their devices (another carrier, Android, an office Wi-Fi); SIPSorcery licence decided 2026-12-05 (kept and disclosed, known-issues 21).

## Window sound, in short
- Viewers of an Invite share hear the program whose window the app shows; the sound follows focus like the picture and stops when nothing is shown, on pause and on mute.
- Captured per program (Windows process loopback), not per window: other windows and tabs of the same program are heard too. Browsers: every tab of that browser.
- Off by default, explicit switch, indicator while sound is sent, mute; an administrator policy value is proposed.
- Officially needs Windows 11 (Microsoft documents build 20348; no Windows 10 release reached it); Windows 10 2004+ reported to work by third parties, not checked.
- Meeting tools sharing the app window do not get this sound. No microphone.
- Needs from the owner: the go / no-go after the proof, Windows 10 or not, a Windows 10 machine if Windows 10 is wanted; other open decisions at the end of the plan.

## Maintenance
When an item starts, changes status or is dropped, edit its row here and the plan's status line in the same change.
