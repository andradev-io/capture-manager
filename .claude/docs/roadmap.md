# Roadmap

Larger work that is planned or under consideration. One row per item; the detail lives in the linked plan.
Bugs and gaps of what already exists are not here: see [known-issues.md](known-issues.md).

| Item | Status | Plan | Size (estimate, not measured) |
|------|--------|------|-------------------------------|
| macOS and Linux support | Proposed 2026-12-04, not decided, nothing started | [plans/cross-platform.md](../plans/cross-platform.md) | 13 to 25 weeks of one person for Windows core split, shared UI, macOS and Linux X11; Wayland on top, size unknown |
| Remote share: "invite people to watch" by link, without a meeting tool | Built 2026-12-05 on branch `feat/remote-invite` (parts A, C, E, F, policy switch, "could not connect" message): not merged, not released, hand-shake Worker not deployed. Tested live on one machine only, through two fix rounds; open findings in known-issues (Invite section). Remaining: remote encoding profile (B), relay decision (D), deployment, checks on more networks and devices, trial with real people; SIPSorcery licence kept and disclosed (decided 2026-12-05) | [plans/remote-invite.md](../plans/remote-invite.md), design [plans/remote-invite-design.md](../plans/remote-invite-design.md); as built [invite.md](invite.md), [invite-worker.md](invite-worker.md); evidence [remote-share-poc.md](remote-share-poc.md) | remaining: part B 3 to 5 days, checks 1 to 2 days, deploy and trial open (estimates from the plan) |
| Share the shown window's sound (Invite first, local web viewer later) | Planned 2026-12-08, after v1.0.0 (candidate for 1.1), no date; nothing built. Proof of concept (phase 0) first | [plans/window-audio.md](../plans/window-audio.md) | not estimated before phase 0 |
| Microsoft Teams extension | Studied 2026-12-17 (reading Microsoft's documentation only, nothing built or tested): **not worth doing**, owner's decision | none | meeting stage tab: prototype 1 to 2 weeks, Teams Store grade 4 to 8 weeks and likely blocked; other routes below |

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

## Microsoft Teams extension, in short (not worth doing)
- Sharing the app window already works in every tenant with no install, no administrator and no Store. No route below adds enough to that.
- Teams has no extension point that lets an app supply, replace or filter the screen-share source; only "share app content to stage" exists. NDI in Teams is output only. Live Share carries no video. Meeting apps do not run on Teams Rooms.
- Meeting stage tab (a Teams app whose stage page is a viewer of the stream): possible, low value. Tab pages must be HTTPS, so `http://127.0.0.1:47800/` cannot be the tab; the Invite viewer page would need its `frame-ancestors 'none'` relaxed for the Teams hosts and a way around the per-viewer approval. Custom app upload is the tenant administrator's choice; the Teams Store asks for a company (Partner Center business verification) and for apps that work on Windows, macOS, web, iOS and Android and give "value beyond hosting an existing website". The free developer tenant is not open to a solo developer.
- Virtual camera (Windows 11 `MFCreateVirtualCamera`): not a Teams extension; the picture lands in the camera tile, which meeting tools treat as a face, so text would likely be unreadable (assumed, not tested). 2 to 4 weeks.
- Real-time media bot (Microsoft Graph): can send screen-share video, but must run on Windows Server in Azure with a public address, needs administrator consent in every tenant, is in developer preview, and routes the picture through a server of ours. 2 to 3 months plus running cost. No.
- RTMP-In / SRT-In: Teams events only (town hall, webinar), set up by the organiser. 1 to 2 weeks, niche.
- Not documented by Microsoft, so unknown: WebRTC, H.264 `<video>`, WebSocket and WebCodecs inside the Teams webview; loopback access from a tab; whether external or anonymous participants see a sideloaded stage app.
- Would reopen it: Teams gaining an extension point for the share source, or a company behind the project plus a real request from users. First step then: a 1 to 2 day spike of the stage tab in screen-share mode on a tenant that allows custom app upload.
- Sources (read 2026-12-17): [apps in meetings](https://learn.microsoft.com/en-us/microsoftteams/platform/apps-in-teams-meetings/teams-apps-in-meetings), [meeting stage](https://learn.microsoft.com/en-us/microsoftteams/platform/apps-in-teams-meetings/build-apps-for-teams-meeting-stage), [tab requirements](https://learn.microsoft.com/en-us/microsoftteams/platform/tabs/how-to/tab-requirements), [Store validation](https://learn.microsoft.com/en-us/microsoftteams/platform/concepts/deploy-and-publish/appsource/prepare/teams-store-validation-guidelines), [developer account](https://learn.microsoft.com/en-us/partner-center/marketplace-offers/open-a-developer-account), [developer program FAQ](https://learn.microsoft.com/en-us/office/developer-program/microsoft-365-developer-program-faq), [NDI](https://learn.microsoft.com/en-us/microsoftteams/use-ndi-in-meetings), [Live Share media](https://learn.microsoft.com/en-us/microsoftteams/platform/apps-in-teams-meetings/teams-live-share-media-capabilities), [media bot requirements](https://learn.microsoft.com/en-us/microsoftteams/platform/bots/calls-and-meetings/requirements-considerations-application-hosted-media-bots), [virtual camera API](https://learn.microsoft.com/en-us/windows/win32/api/mfvirtualcamera/nf-mfvirtualcamera-mfcreatevirtualcamera).

## Maintenance
When an item starts, changes status or is dropped, edit its row here and the plan's status line in the same change.
