# Roadmap

Larger work that is planned or under consideration. One row per item; the detail lives in the linked plan.
Bugs and gaps of what already exists are not here: see [known-issues.md](known-issues.md).

| Item | Status | Plan | Size (estimate, not measured) |
|------|--------|------|-------------------------------|
| macOS and Linux support | Proposed 2026-12-04, not decided, nothing started | [plans/cross-platform.md](../plans/cross-platform.md) | 13 to 25 weeks of one person for Windows core split, shared UI, macOS and Linux X11; Wayland on top, size unknown |
| Remote share: "invite people to watch" by link, without a meeting tool | Two proofs done 2026-12-04: web viewer behind a tunnel, and WebRTC peer to peer. Owner chose WebRTC, for home and freelance use. Worked from one phone on another network without a relay; plan proposed 2026-12-04, not decided, nothing in the app | [plans/remote-invite.md](../plans/remote-invite.md); evidence in [remote-share-poc.md](remote-share-poc.md) | about 4 to 5 weeks of one person for phases 1 to 5, after 1 to 2 days of checks |

## macOS and Linux support, in short
- Not a port: window list, focus events, capture, drawing, video encoding, hotkey and tray are Windows APIs and are written again per system. Profiles, the bridge, the web viewer and the site carry over.
- Order proposed: proofs on each system (go / no-go), split a neutral core out on Windows, one UI, macOS, Linux X11, then Wayland.
- Wayland withholds the window list and focus events from ordinary apps, so following the focus between picked windows is only partly possible there.
- Needs from the owner before it can start: the decision to do it, a Mac and an Apple Developer account, a Linux test machine.
- Open decisions (shared UI or one per system, supported Linux desktops, cheaper macOS-only alternative): listed at the end of the plan.

## Invite (watch my window by link), in short
- Presenter presses Invite, gets a link; each viewer is approved by hand; picture goes peer to peer, encrypted end to end.
- Not a meeting tool, not on by default, no way around a network that blocks it; a policy switch removes it.
- Needs a small public hand-shake service on the owner's domain (never sees video). No relay in the first version.
- Needs from the owner before it can start: more network checks with their devices, a Cloudflare account and DNS, the open decisions at the end of the plan.

## Maintenance
When an item starts, changes status or is dropped, edit its row here and the plan's status line in the same change.
