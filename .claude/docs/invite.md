# Invite (share by link): app side

Design and wire protocol: [../plans/remote-invite-design.md](../plans/remote-invite-design.md). Authoritative wire types: `src/Remote/invite-worker/src/protocol.ts`. Worker side: `invite-worker.md` (WP-A).

## Components (`Domain/Remote`)
| Type | Role |
|---|---|
| `RemoteShareService` (internal, `IRemoteShareService`) | Share life Off -> Starting -> Live (<-> Reconnecting) -> Stopping -> Off; viewers (Waiting / Connecting / Watching); approval; timers; frame sender; view state. One lock (`_gate`), never held while calling out. Events go through one background queue (in order, never on the caller's thread) |
| `InviteSignalingClient` (internal, `IInviteTransport`) | `POST /api/shares` (HttpClient, no redirects, no cookies, 15 s) and the presenter WebSocket (`Authorization: Bearer`, no Origin header, 64 KiB frames, completes the close handshake). Created lazily: nothing on the network before `StartAsync` |
| `RemoteViewerConnection` (internal, `IRemotePeer`) | One SIPSorcery `RTCPeerConnection` per allowed viewer: H.264 send-only track (PT 96, fmtp `level-asymmetry-allowed=1;packetization-mode=1;profile-level-id=42e01f`), data channel `state`, non-trickle offer: waits (<= 2.5 s) until gathering is complete AND, with a STUN server configured, a server-reflexive candidate arrived; SIPSorcery reports both after `setLocalDescription` on every peer but the first and leaves them out of the local description, so `OfferSdp` adds the late candidates and drops IPv6 link-local / unique-local ones (useless remotely, bloat). Typical offer: 1 host + 1 srflx per m-line, ~1.4 KB, ~20-85 ms. Peer `failed` / `closed` = lost at once; `disconnected` = lost only after 5 s (ICE recovers from short blips). RTCP PSFB PLI / FIR (`OnReceiveReport`) -> `KeyFrameRequested`. SIPSorcery's offer already carries `a=rtcp-fb:96 nack pli` and `ccm fir` (checked by a test) |
| `InviteSeal` (internal) | HKDF-SHA256 + AES-256-GCM, exactly `SEAL` in protocol.ts; reproduces `SEAL_TEST_VECTOR` (see "Protocol vector note") |
| `ViewerNameSanitizer` | Name shown to the presenter: control chars, bidi overrides / isolates / marks, zero-width characters (U+200B..U+200D, U+2060, U+FEFF) removed (same rule as the page); whitespace collapsed; <= 40 UTF-16 chars cut on whole characters; markup kept as literal text. Nothing readable left = join refused as `invalid-link` (protocol.ts has no other decision reason; the page refuses such names before sending) |
| `ViewStateReducer` | `{show = !paused && (focused || app shows a picture || frame encoded < 700 ms ago), paused}`: the only thing on the data channel. "App shows a picture" = `IVideoStream.IsShowingPicture` (capture running and delivered a frame): keep-last / fixed-window fallbacks with a still window produce no frames (Windows Graphics Capture sends none for unchanged content) and must not blank viewers |
| `RegistryRemoteSharePolicy` (public, `IRemoteSharePolicy`) | HKLM 64-bit view only, read on every check; `IMachinePolicyReader` seam for tests |
| `InviteProtocol`, `InviteServiceAddress` | Constants, wire DTOs (camelCase, `JsonSerializerDefaults.Web`, nulls omitted), URL checks and builders |

Hooks outside `Remote/` (narrow): `IFocusBridge.SharedViewState` + `SharedViewStateChanged` (raised by `Publish` / `PublishBlurred` / `PublishPaused` before the `_started` check, so remote viewers follow pause and focus even when the local port did not open; no title, process or handle), `IVideoStream.SetRemoteViewerCount` (encoder runs while local + remote > 0), `IVideoStream.IsShowingPicture` (true from the first captured frame until `OnCaptureStopped`).

DI: `services.AddRemoteShare()` (needs `AddFocusBridge` and `AddProfiles`): options from the environment, `RegistryRemoteSharePolicy`, one `RemoteShareService` singleton. Resolving it opens nothing.

## Flow (app)
1. `StartAsync`: policy -> URL check -> `POST /api/shares {v:1,maxViewers,lifetimeSeconds}` -> 32 random bytes (`RandomNumberGenerator`, new per share) -> presenter socket -> waits for `ready` (10 s, else `ServiceRefused`) -> Live. Link `{service}/s/{code}#k={secret}`. Expiry = min(service `expiresAt`, now + lifetime).
2. `join`: policy re-checked first (turned on while live -> share ends `DisabledByPolicy`). Sealed name opened with the secret (purpose `join`, AAD code + viewerId). Failure, bad JSON or empty name -> `decision allow:false reason:invalid-link`, logged as "join refused", no `JoinRequested`.
3. `Allow`: refused (`ShareFull`) when Connecting + Watching >= limit. Else Connecting, `decision allow:true`, only then the peer is created and the sealed offer sent. Handshake timer 30 s from Allow.
4. `answer`: opened (purpose `answer`) and applied; connect timer 10 s. Timeout, bad answer or a failed peer -> `failed{viewerId}` to the service, slot freed, `ViewerConnectFailed`.
5. Connected -> Watching, key frame now, current state on the data channel. Lost while watching -> `failed{viewerId}` (frees the service slot; the page says the connection failed, not "removed"). Also raises `ViewerConnectFailed` with `Status = Watching` (a never-connected viewer comes with `Status = Connecting`); the UI words the two cases by that status.
6. `Deny` -> `decision allow:false`. `Remove` -> peer closed + `remove`. `left` from the service -> peer closed, nothing more sent for it; a later `error unknown-viewer` (race with our last message) is ignored without a log line.
7. `StopAsync(reason)` (idempotent, every end: user, expiry, policy, service lost): `{"show":false,"paused":false}` on each peer's data channel, 150 ms for SIPSorcery to send it (only when a peer exists; its SCTP shutdown does not wait for queued data), peers closed, `end`, socket closed (2 s bound), state Off, `LastEndReason`.

Frames: `FrameEncoded` (encoder thread) only stores the frame in a latest-wins slot and signals; one sender loop per share calls `SendVideo(duration, accessUnit)` on watching peers. Duration = elapsed time at 90 kHz, clamped 1..90000 (first frame 3000). A key frame overtaken by a delta frame triggers a (limited) key frame request. Browser PLI / FIR -> `RequestKeyFrame` through `RequestLimiter` (1 s). Picture shown again after hidden -> one limited key frame request.

View state: recomputed on `SharedViewStateChanged` (on a pool thread) and every 200 ms (for the 700 ms frame rule); sent only when it changes, plus on channel open / connect.

Reconnect: socket lost -> Reconnecting (watchers keep watching; `Allow`/`Deny` return `NotLive`, `Remove` works locally) -> retries after 1, 2, 4, 8, 8 ... s, each needing `ready` -> Live. Connection errors and 5xx: retry. 404 / 401 on the socket, or `error not-found|unauthorized|ended|expired` instead of `ready` (the Worker restarted: rooms are memory only) -> stop at once with `ServiceLost`. Nothing within `ReconnectGrace` (30 s) -> Stop `ServiceLost`. Service `ended expired` -> `Expired`; `ended replaced` -> `ServiceRefused`. Ping every 25 s.

## Settings, environment, policy
| What | Where | Default / range |
|---|---|---|
| Viewer limit | `AppSettings.InviteViewerLimit` | 5, clamped 1..10 (also by the service's answer) |
| Link lifetime | `AppSettings.InviteLinkLifetimeMinutes` | 120, clamped 5..480 |
| Service URL | `CAPTURE_MANAGER_INVITE_URL` | placeholder `https://invite.capture-manager.invalid/` -> `ServiceNotConfigured`. https required, http only on loopback; no query, fragment or user info; `.invalid` hosts refused |
| STUN | `CAPTURE_MANAGER_STUN` (comma list, only `stun:` kept) | `stun:stun.cloudflare.com:3478` |
| Policy | HKLM `SOFTWARE\Policies\Codescovery\CaptureManager` DWORD `DisableInvite` = 1 | `IsAvailable` false, `StartAsync` -> `DisabledByPolicy`; while live re-read on every join and every 60 s (`TimeProvider` timer): set -> share ends `DisabledByPolicy`. HKCU ignored |

Timeouts (from `RemoteShareOptions`): connect 10 s, handshake 30 s, ICE gathering 2.5 s, reconnect grace 30 s, key frame requests 1/s, ping 25 s.

## What is logged
Lifecycle lines prefixed `Invite:` (share live with limit and minutes, someone asks to join, join refused, viewer watching N, could not connect + reason word, removed, left, lost, reconnecting / reconnected, ended + reason, service error code from the closed protocol set). Never: link, code, secret, token, viewer ids, names, SDP, ICE candidates, IP addresses. SIPSorcery's own logging is not wired to `AppLog`.

## Tests (`Tests/.../Remote`)
`InviteSealTests` (vector, wrong secret / purpose / code / viewer id, tampered, malformed, limit), `ViewerNameSanitizerTests`, `RemoteShareBasicsTests` (reducer, policy seam, options, URL rules, wire names, RTP duration), `RemoteShareServiceTests` (fake transport, fake peers, `ManualTimeProvider`: nothing before start, policy, start errors, link shape, clamping, secret per share, stop, expiry, ping, join / bad seal / hostile names, no offer before Allow, ShareFull, deny, remove, left, connect + handshake timeout, key frame limiter, frames, view state incl. 700 ms rule, no title/process/handle on the wire, reconnect within / past grace, events on a pool thread), `RemoteViewerConnectionTests` (real SIPSorcery offer SDP, PLI / FIR parsing), `RemoteShareResilienceTests` (fix round 1: invisible names, keep-last still picture, peer lost -> `failed`, 5 s disconnected grace, 404 / not-found on reconnect, 5xx retry, unknown-viewer race, policy turned on while live), `RemoteShareEndingTests` (fix round 2: ended state before peers close on stop / service lost / policy, flush delay, 60 s policy timer), `StillFrameSchedulerTests` (repeat after 100 ms, 2 s heartbeat for remote viewers only, no repeat without held frame / viewers, timer only while watched), `OfferSdpTests`, `TesterLiveStunTests` (gated by `CAPTURE_MANAGER_LIVE_STUN=1`: real STUN, three offers in one process each with srflx), `InviteSignalingClientTests` (real HTTP / WebSocket against a loopback stand-in: JSON body, no Origin, Bearer, refused vs unreachable, close handshake), `AddRemoteShareTests`.

## Run against a local Worker
1. Worker: `cd src/Remote/invite-worker && npm ci && npm run dev` (http://127.0.0.1:8787; see invite-worker.md for why not plain `npx wrangler dev`).
2. App: `set CAPTURE_MANAGER_INVITE_URL=http://127.0.0.1:8787` (optionally `CAPTURE_MANAGER_STUN=...`), then `dotnet run --project src/Presentation/CodescoveryCaptureManager.App` (`Startup.cs` calls `services.AddRemoteShare()`; in a Debug build `CAPTURE_MANAGER_FAKE_INVITE=1` swaps in the fake instead).
3. Pick a window, Invite, copy the link, open it in Chromium (`http://127.0.0.1:8787` is a secure context), type a name, Allow in the app. Measured on one machine: picture about 0.9 s after Allow; Pause blanks it; Stop ends it.
4. Check the log (`%AppData%\CodescoveryCaptureManager\logs\capture-manager.log`): only `Invite:` lifecycle lines, no code / name / `a=candidate` / addresses.

## Protocol vector note
Fixed 2026-12-05: `SEAL_TEST_VECTOR.cases[1]` (purpose `offer`) in protocol.ts now has the 17-character plaintext with literal backslash escapes and the matching sealed value; `InviteSealTests` uses the same text. Both sides reproduce both cases.

## Verified / not verified
- Verified 2026-12-05 on one machine only (local `wrangler dev`, real app, headless Edge): Allow to picture about 0.9 s, 80 to 84 frames/s, Stop to viewer "ended" 0.15 s. Not tried: another network or NAT, blocked UDP, phones, Firefox, Safari, a deployed Worker, the HKLM policy live. Whether Chrome's PLI arrives through SIPSorcery's `OnReceiveReport` in a live session was not checked separately (parsing is unit-tested).
- Candidates found after the 2.5 s limit are not sent (non-trickle by design).
- Still window (keep-last or not): `VideoStreamService` re-encodes the last captured frame as a key frame 100 ms after a key frame request with no new frame (the viewer's connect asks for one) and every 2 s while an Invite viewer watches and nothing changes (web-ui.md, "Still window"). Unit-tested decision logic (`StillFrameSchedulerTests`); not checked live.
