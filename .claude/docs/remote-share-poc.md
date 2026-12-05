# Remote share: proof of concept (2026-12-04)

Two proofs in this file: the web viewer behind a tunnel (first), then WebRTC, peer to peer (second, the
direction the owner chose on 2026-12-04: "invite people to watch what you are streaming", for home and
freelance use).

Question from the owner: the web viewer already shows the shared window in a browser; can a tunnel (ngrok or an
open source one) give other people access to that share, without Teams or another meeting tool?

Answer from this proof: **yes, it works**, with a small gate in front of the app. It is a proof, not a feature:
nothing here ships in the app, and the list under "Before this can be a feature" is not done.

## What was built
`.claude/scripts/remote-share-poc/` (Node 22, standard library only):
- `proxy.mjs`: a gate that listens on loopback and forwards to the app's web viewer. It adds what a bare tunnel
  lacks: a secret in the link (`/?k=<secret>`, exchanged for an `HttpOnly; SameSite=Strict; Secure` cookie and
  removed from the address bar by a redirect), a limit on simultaneous viewers, and the Host / Origin rewrite the
  app needs (the app only answers loopback callers). It logs each viewer and the traffic every 5 s.
- `measure.mjs`: one viewer straight on the app and one through the share link in the same process, frames matched
  by content, so the delay the link adds is measured per frame.

One change in the product, needed for any HTTPS front and harmless otherwise: the page now opens `wss://` when it
was loaded over `https://` (`src/Web/.../hooks/useStream.ts`). Before, it always opened `ws://`, which a browser
refuses from an HTTPS page.

Chain: `app (127.0.0.1:<port>)` <- `proxy.mjs (127.0.0.1:8787)` <- tunnel client <- tunnel service <- viewer's browser.
The app is never exposed directly; the tunnel points at the gate.

## How to run it
```bash
# 1. Start Capture Manager and read the web viewer port in its status bar (47800, or 37800 when that is taken).
# 2. Gate (prints the share path with a fresh secret):
node .claude/scripts/remote-share-poc/proxy.mjs --target 47800 --max-viewers 3
# 3. Tunnel to the gate, any of:
ngrok http 8787
cloudflared tunnel --url http://127.0.0.1:8787
# 4. Send people: <tunnel address> + the share path the gate printed.
# Stop sharing: stop the tunnel or the gate.
```

## What was measured
Machine and line of the owner, ngrok free plan, region `sa`. The "remote" viewer ran on the same machine, so the
path was machine -> ngrok edge -> machine: it shows what the tunnel adds, not what a viewer far away gets.

| Check | Result |
|---|---|
| No secret, wrong secret (local and through the tunnel) | 403 |
| Right secret | 302 to `/`, cookie set (`Secure` through the tunnel); secret no longer in the address |
| WebSocket without the cookie | 403 |
| App reached directly with a foreign `Origin` | 403 (the app's own rule, unchanged) |
| Third viewer with `--max-viewers 2` | refused (503), logged |
| Real browser through the tunnel (embedded Chromium) | picture decoded and drawn; page showed `1282x752 · 79 fps · 0.9 Mbps`; secure context, WebCodecs available |
| Slide-like window (still page, clock, small moving bar), 30 s | local and remote both 81 frames/s, 0.95 Mbps; delay added by the link p50 3 / p95 4 / max 12 ms |
| Noise window (worst case), 30 s | local and remote both 62 frames/s, 7.2 Mbps; delay added p50 6 / p95 8 / max 36 ms; 3 of 1851 frames not seen remotely inside the window |
| Gate alone (no tunnel), 10 s | delay added p50 0 / max 2 ms |
| After stopping the tunnel | public address answers 404 |

## Not measured, not tried
- A viewer on another network, another country, Wi-Fi or mobile data. The numbers above have the edge server close
  to the sender on both legs.
- More than two viewers, long sessions, the tunnel's free-plan limits (ngrok shows a notice page to each new
  visitor on the free plan, and caps traffic; neither limit was hit or looked up).
- cloudflared, zrok, frp or any other tunnel: only ngrok was run. The gate is tunnel-agnostic by design, which is
  untested.
- Safari and Firefox (WebCodecs support differs), phones.
- A slow or stalled remote viewer over a real network. The app now drops a viewer that does not take a message
  within 3 s (known-issues 5f); how that behaves on a bad line is unknown.

## Found along the way
- The focus message tells every viewer the window title, the process name and the window handle. Fine on
  loopback; for remote viewers it is more than they need.
- The stream is tuned for loopback: about 80 frames/s even for a still slide, and the bitrate floor is 4 Mbps of
  target (0.95 Mbps real on a still page, 7 Mbps on hard content). Each viewer is one more upload of that size.
- The app has no notion of a remote viewer: its status bar counts viewers but cannot tell them apart, and there is
  no stop-sharing control beyond pause.

## Before this can be a feature
1. Secret and viewer limit inside the app (not in a side program), with a new secret per share and a visible
   "shared remotely, N viewers" state plus a stop button. The privacy promise depends on it.
2. A remote profile: lower frame rate and bitrate; strip title, process name and handle from the focus message.
3. Decide the tunnel: user-supplied address first (any tool), then optionally the app starting one.
4. Try it from another network and on phones; measure with the stream rig (stream-testing.md).
5. Superseded 2026-12-04: the owner chose WebRTC as the way to go (next section). Items 1, 2 and 4 still apply.

Not a replacement for a meeting tool: no audio, no chat, no participants. It is a "watch my window" link.

---

# Second proof: WebRTC, peer to peer (2026-12-04)

Why: with the tunnel, every frame goes through a third party's servers, decrypted there. With WebRTC the
picture goes from the presenter's machine to the viewer's browser, encrypted end to end (DTLS-SRTP); a server
is needed only to exchange the connection hand-shake (a few kilobytes per viewer).

Scope decided by the owner: home and freelance use. Companies that block this kind of traffic install the app
and share its window in their meeting tool. The app must not try to get around a network block.

## What was built
`.claude/scripts/remote-share-poc/webrtc/` (.NET 10, [SIPSorcery](https://github.com/sipsorcery-org/sipsorcery) 10.0.21, BSD-3-Clause plus a use restriction, see known-issues 21):
- `Program.cs`: connects to the app's local WebSocket as one more viewer, takes the H.264 frames and re-sends
  them over WebRTC **without re-encoding** (`RTCPeerConnection.SendVideo`). It also serves, on loopback only,
  the viewer page and the hand-shake (`POST /offer`, `POST /answer`), behind the same secret link -> cookie and
  viewer limit as the first proof. A data channel carries `{"show":bool,"paused":bool}`: no window title, process
  name or handle leaves the machine.
- `viewer.html`: a `<video>` element (the browser's own H.264 decoder: no WebCodecs needed, so no HTTPS-only
  API and wider browser support), blank while paused or while nothing is shared, and a line with what the
  browser measures (path type, size, frames/s, Mbps, loss, jitter, buffer).

Chain: `app` -> `ccm-webrtc-poc` -> (UDP, direct) -> viewer's browser. Only the page and the hand-shake go
through the public address (here: ngrok pointed at the loopback port; in a product, a small service).

## How to run it
```bash
dotnet run --project .claude/scripts/remote-share-poc/webrtc -- --app ws://127.0.0.1:<app port> --max-viewers 3
ngrok http 8788        # or any HTTPS front for 127.0.0.1:8788; carries the page and the hand-shake only
# Send people: <public address> + the share path the program printed.
```

## What was measured
Same machine for presenter and viewer (embedded Chromium), slide-like window 1282x752.

| Check | Result |
|---|---|
| No secret, wrong secret, `POST /offer` without the cookie | 403 |
| Offer without an H.264 format line | browser's answer refused (`VideoIncompatible`); fixed by declaring `packetization-mode=1;profile-level-id=42e01f` |
| Picture, page opened on loopback | decoded and drawn; 76 to 83 frames/s, 0.8 to 1.15 Mbps, 0 packets lost, jitter 1 to 3 ms, browser buffer 11 to 12 ms |
| Picture, page opened through the public address (HTTPS) | same: 79 to 81 frames/s, 0.84 to 1.11 Mbps, 0 lost, buffer 9 to 10 ms |
| What went through the tunnel during that run | 11 requests: page, redirect, 1 offer, 1 answer, 7 stats posts. No video |
| Pause hotkey in the app | viewer blanked, "The presenter paused sharing."; frames/s 0 |
| Resume, then focus on the picked window | picture back |
| Third viewer with `--max-viewers 2` | 503, logged |
| Tunnel stopped | public address 404 |

### From another network (owner's iPhone, Safari, 2026-12-04)
The owner opened the link on an iPhone and confirmed the picture. What the phone reported for about 45 s:

| | |
|---|---|
| Path | `srflx/srflx udp`: direct between the two public addresses found by STUN, no relay |
| Picture | 1282x752, 75 to 82 frames/s, 0.77 to 1.1 Mbps |
| Loss, jitter | 0 packets lost, jitter 2 to 5 ms |
| Round trip | 33 to 44 ms |
| Browser buffer | 21 to 22 ms |
| Through the tunnel | page, redirect, 1 offer, 1 answer, stats posts. No video |

Which network the phone was on was not checked from here (asked: mobile data, Wi-Fi off); the path type and the
round trip fit a different network than the presenter's. One phone, one carrier, one home router: it shows the
direct path can work, not how often it does.

**Found in this run:** the link was sent through WhatsApp, and WhatsApp's link preview fetched it (secret
included, 26 s before the phone did) and got the page. It did no hand-shake, so it saw no video, but a secret
in the link is read by any chat app that previews links. Presenter approval per viewer (feature list, item 4)
is what makes that harmless.

## Not measured, not tried
- **More networks.** One phone worked. Carriers and routers with strict NAT are the case that needs a relay
  (TURN); none was met, so how often that happens is unknown.
- Packet loss. The sender does not answer the browser's key-frame requests (PLI) yet: after loss the picture
  would stay broken until the next key frame the app sends by itself.
- Bandwidth adaptation: the app encodes for loopback (about 80 frames/s, 4 Mbps target). Nothing lowers it for a
  slow viewer.
- Hard content (the noise window), more than one real viewer, long sessions (the phone run was 45 s), Firefox, Android, desktop Safari.
- The stream's H.264 profile against what the offer declares (`42e01f`, constrained baseline). Chromium decoded
  it; a strict decoder might not.

## Before this can be a feature
Planned in [plans/remote-invite.md](../plans/remote-invite.md) (proposed, not decided). In short:
1. Test from more networks (one phone worked without a relay); decide on TURN (own server, a paid service, or none with a clear "could not
   connect" message).
2. Move the sender into the app (`Domain/Streaming` already has the frames; no WebSocket hop), off by default.
3. Hand-shake service on the owner's domain (idea: a small Cloudflare Worker): it holds offers and answers for a
   minute, never sees video. Decide who runs it and what it logs.
4. In the app: "Invite" button, new secret per share, link expiry, presenter approves each viewer, viewer list,
   stop button, state visible in the status bar.
5. Answer key-frame requests from the browser; a remote encoding profile (lower frame rate and bitrate).
6. A policy switch to disable remote sharing for managed machines, and a LAN-only mode.
7. SIPSorcery: BSD-3-Clause plus an additional use restriction (see known-issues 21); notice in `THIRD-PARTY-NOTICES.md` (done 2026-12-05).
