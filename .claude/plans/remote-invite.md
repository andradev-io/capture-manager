# Plan: Invite (watch my window by link)

Status: **built 2026-12-05, merged to `main`, in the pre-release v1.0.0-rc1 (2026-12-08) and the stable v1.0.0 (2026-12-14), still a preview; hand-shake Worker live at `cm.wk.andradev.io` since 2026-12-05, one real share run through it (2026-12-08, owner's report)** (plan
written 2026-12-04). Listed in [docs/roadmap.md](../docs/roadmap.md).
- Done: A (sender in the app), C (hand-shake Worker, runs locally with `wrangler dev`), E (WPF UI), F (viewer page), the
  "could not connect" message (part D's first-version item), the policy switch, key-frame requests through `RequestLimiter`.
- Not done: B (remote encoding profile), D relay (TURN), deployment on the owner's Cloudflare account and domain, phase 0 checks on
  more networks and devices, trial with real people (phase 6), site text.
- Tested live on one machine only, through two fix rounds (last run 2026-12-05: local Worker, real app, headless Edge 158; results
  in docs/invite.md). Open findings: docs/known-issues.md, Invite section. Until the Worker is deployed and the app gets its
  address, the feature says "not set up" (superseded 2026-12-05: the app defaults to `https://cm.wk.andradev.io/`).
- SIPSorcery licence: decided 2026-12-05, kept and disclosed (README, release notes, `THIRD-PARTY-NOTICES.md`; decisions.md).
- Needed from the owner: a Cloudflare account and DNS for the
  hand-shake service, the STUN server choice, tests from other networks and devices (another carrier, Android, office Wi-Fi, phones).
- As built: [docs/invite.md](../docs/invite.md), [docs/invite-worker.md](../docs/invite-worker.md); deviations from the design in
  [remote-invite-design.md](remote-invite-design.md) "As built".
Evidence it rests on: [docs/remote-share-poc.md](../docs/remote-share-poc.md) (second proof, WebRTC).
Design, wire protocol and work packages for parts A, C, E, F: [remote-invite-design.md](remote-invite-design.md) (2026-12-04).

Asked by the owner: an easy way to "invite people to watch what you are streaming" with a link, without a
meeting tool in the middle. For home and freelance use. Companies install the app and share its window in the
tool they already have.

## What it is
The presenter presses **Invite** in the app and gets a link. Whoever opens it asks to join; the presenter allows
or denies each one. Allowed viewers see, in their browser, exactly what the app shows: the focused picked
window, blank when paused or when nothing is shared. The picture goes from the presenter's machine straight to
the viewer's browser, encrypted end to end (WebRTC, DTLS-SRTP).

## What it is not
- Not a meeting tool: no audio, no chat, no accounts, no recording, no remote control.
- Not a way around a network that blocks it. When the direct path fails, the viewer gets a clear message and the
  presenter shares the app window in a meeting tool instead. No tunnelling tricks, no port hopping.
- Not on by default, and nothing listens or calls out until the presenter presses Invite.

## Rules the design must keep (privacy promise)
1. The link alone is never enough. A chat app that previews links reads the secret in it (seen with WhatsApp in
   the proof). Each viewer is approved by the presenter, by hand, every time.
2. Remote viewers receive the picture and "paused / nothing shared". Never the window title, the process name
   or the window handle.
3. While a share is live the app shows it at all times (status bar and tray): who is watching, and one
   **Stop sharing** control that ends every viewer at once.
4. A new secret per share. The link dies when the share stops and after a time limit (default 2 hours, estimate
   to be tuned).
5. Pause in the app blanks remote viewers exactly as it blanks local ones (same code path, not a second rule).
6. The hand-shake service never sees video and stores nothing after the hand-shake.
7. An administrator can turn the feature off for a machine; the button then does not exist.

## Parts

### A. Sender inside the app
- New `Domain/Remote/` (name open): `RemoteShareService` (state, secret, viewers, approval),
  `RemoteViewerConnection` (one `RTCPeerConnection`, H.264 track, state data channel).
- Frames come from the encoder event (`VideoStreamService.FrameEncoded`, `EncodedFrame`), not from the WebSocket
  as in the proof. `FocusBridgeService` is not touched by remote viewers and stays loopback-only.
- State for the data channel comes from the same source the bridge uses for focus and pause, reduced to
  `{show, paused}`.
- Library: SIPSorcery, as in the proof. Licence: BSD-3-Clause plus an additional use restriction (found 2026-12-05 in the package's `LICENSE.md`; kept and disclosed by the owner's decision of 2026-12-05, known-issues 21). Notice in `THIRD-PARTY-NOTICES.md`.
- Key frames: answer the browser's request (PLI / FIR) by calling `RequestKeyFrame`, through `RequestLimiter`
  (at most 1 per second, as local viewers already have).
- Viewer limit: 5 (estimate; each viewer is one more upload from the presenter's line).
- A viewer that does not connect within 30 s, or is denied, frees its slot.

### B. Remote encoding
Today: about 80 frames/s, 4 Mbps target, tuned for loopback. Too much for an uplink, and one viewer with
packet loss gets a broken picture until the next key frame.
- Proposed: a second `H264Encoder` instance that runs only while a share is live: 30 frames/s, 1.5 Mbps target
  (both estimates, to be measured), key frame on request and every few seconds.
- Not in the first version: adapting the bitrate to each viewer's line.
- To verify first: that the hardware encoders on the test machines accept two sessions at once; fall back to
  one shared stream with the remote settings if not.

### C. Hand-shake service
A small public service that passes the offer and the answer between the app and the browser, and serves the
viewer page.
- Proposed: Cloudflare Worker on the owner's domain (for example `cm.andradev.io/w/<code>`), with a short-lived
  store for the two messages (about 60 s).
- The app keeps one outgoing connection to it while a share is live (WebSocket), so nothing on the presenter's
  machine accepts connections from the internet.
- It sees: share code, offer and answer (which contain IP addresses of both sides), the name the viewer typed.
  It must not log them. It never sees the secret used for approval nor any video.
- Abuse limits: rate limit per address, cap on waiting viewers per share, codes that cannot be guessed
  (at least 128 bits).
- Needs from the owner: Cloudflare account, DNS for the domain, and the decision to run a public service.
- STUN: a public STUN server tells each side its address (the proof used Google's). Decide which one; it learns
  IP addresses, nothing else.

### D. Relay (TURN)
Not in the first version. One phone on another network connected directly. Networks with strict NAT will not;
how often is unknown.
- First version: detect "could not connect" in 10 s and say so on both sides, with the advice to share the app
  window in a meeting tool.
- Later, only if people hit it: a relay. The video would pass through it, still encrypted end to end, and it
  costs money per gigabyte.

### E. App UI (WPF)
- **Invite** button near the web viewer controls: starts the share, shows the link with Copy, and the time
  left.
- Join request: non-modal prompt with the name the viewer typed, Allow / Deny. No "allow everyone" switch in
  the first version.
- Status bar and tray: "Shared by link: N watching", list of viewers with Remove, and **Stop sharing**.
- Settings: viewer limit, link lifetime.
- Policy switch: machine-level setting (registry under `HKLM`, name open) that removes the feature.
  Documented for administrators.

### F. Viewer page
- Served by the hand-shake service, not by the app. Plain `<video>`, as in the proof (worked in Chromium and
  iPhone Safari).
- States: enter name, waiting for approval, denied, connecting, picture, paused, nothing shared, share ended,
  could not connect.
- No statistics line for viewers; keep it behind a query switch for testing.
- Follows `DESIGN.md` and the site's identity.

## Phases
Sizes are estimates for one person, from the proof and from reading the code. None is measured.

| # | Phase | Done when | Estimate |
|---|---|---|---|
| 0 | Checks before code: a second network (Android, another carrier, an office Wi-Fi); hard content with forced packet loss; two hardware encoder sessions at once | results written in remote-share-poc.md; go / no-go on "no relay" and on the second encoder | 1 to 2 days, needs the owner's devices |
| 1 | Sender in the app, loopback hand-shake (no public service yet), secret, viewer limit, state channel, key-frame requests | a browser on the same machine watches through the app alone; unit tests for state, limit, expiry | 1 week |
| 2 | Remote encoding profile | measured frames/s and Mbps on the stream rig; local viewers unaffected | 3 to 5 days |
| 3 | Approval, viewer list, Stop sharing, status bar, tray, settings | e2e script: deny blocks, allow shows, stop ends all, pause blanks | 1 week |
| 4 | Hand-shake service and viewer page on the domain | a phone on mobile data joins by link with no tunnel tool | 1 week, needs the owner's Cloudflare account |
| 5 | Policy switch, "could not connect" path, docs, site text, third-party notice | switch removes the button; docs and known-issues updated | 2 to 3 days |
| 6 | Trial with real people before release | list of what broke | open |

Total for phases 1 to 5: about 4 to 5 weeks of one person (estimate).

## Tests
- Unit (xUnit, `src/Tests`): secret compare, expiry, viewer limit, approval state machine, state reduction
  (title, process and handle never present in what is sent).
- Stream rig ([docs/stream-testing.md](../docs/stream-testing.md)): remote profile numbers; local viewers with
  and without a live share.
- e2e (UI Automation, [docs/e2e-testing.md](../docs/e2e-testing.md)): Invite, Allow / Deny, Stop, pause.
- By hand, on real networks: each release candidate from at least two outside networks.

## Risks
- **Direct path fails more often than one phone test suggests.** Mitigation: phase 0, the clear message, relay
  later.
- **SIPSorcery**: mostly one maintainer; it becomes part of a security-sensitive path. Mitigation: pin the
  version, keep it behind `RemoteViewerConnection` so it can be replaced.
- **Presenter's uplink**: each viewer is one more upload. Mitigation: low viewer limit, remote profile.
- **Running a public service**: abuse, downtime, cost. Mitigation: it holds only the hand-shake; rate limits;
  free tier limits looked up before phase 4 (not looked up yet).
- **IP addresses**: with a direct path, presenter and viewer learn each other's public IP address. That is how
  WebRTC works. Say it in the UI text and on the site.
- **Second encoder not available** on some machines. Mitigation: one shared stream with the remote settings.

## Not decided (owner)
1. Go or no-go for the feature after phase 0.
2. Domain and Cloudflare account for the hand-shake service; who is responsible for it.
3. Which STUN server.
4. Viewer limit and link lifetime defaults.
5. Whether viewers must type a name, or approval shows only "someone wants to watch".
6. Relay: never, later on demand, or from the start.
7. Second encoder for remote viewers, or one shared stream at the remote settings.
8. Fate of the first proof (tunnel in front of the web viewer): keep as a script, or delete.
