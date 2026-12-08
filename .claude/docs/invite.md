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
| Service URL | `CAPTURE_MANAGER_INVITE_URL` | unset or blank: `https://cm.wk.andradev.io/` (`DefaultServiceUrl`, the owner's Worker). Set but not a URL: placeholder `https://invite.capture-manager.invalid/` -> `ServiceNotConfigured` (a mistyped value never falls back to the public service). https required, http only on loopback; no query, fragment or user info; `.invalid` hosts refused |
| STUN | `CAPTURE_MANAGER_STUN` (comma list, only `stun:` kept) | `stun:stun.cloudflare.com:3478` |
| Policy | HKLM `SOFTWARE\Policies\andradev-io\capture-manager` DWORD `DisableInvite` = 1 | `IsAvailable` false, `StartAsync` -> `DisabledByPolicy`; while live re-read on every join and every 60 s (`TimeProvider` timer): set -> share ends `DisabledByPolicy`. HKCU ignored |

Timeouts (from `RemoteShareOptions`): connect 10 s, handshake 30 s, ICE gathering 2.5 s, reconnect grace 30 s, key frame requests 1/s, ping 25 s.

## What is logged
Lifecycle lines prefixed `Invite:` (share live with limit and minutes, someone asks to join, join refused, viewer watching N, could not connect + reason word, removed, left, lost, reconnecting / reconnected, ended + reason, service error code from the closed protocol set). Never: link, code, secret, token, viewer ids, names, SDP, ICE candidates, IP addresses. SIPSorcery's own logging is not wired to `AppLog`.

## Tests (`Tests/.../Remote`)
`InviteSealTests` (vector, wrong secret / purpose / code / viewer id, tampered, malformed, limit), `ViewerNameSanitizerTests`, `RemoteShareBasicsTests` (reducer, policy seam, options, URL rules, wire names, RTP duration), `RemoteShareServiceTests` (fake transport, fake peers, `ManualTimeProvider`: nothing before start, policy, start errors, link shape, clamping, secret per share, stop, expiry, ping, join / bad seal / hostile names, no offer before Allow, ShareFull, deny, remove, left, connect + handshake timeout, key frame limiter, frames, view state incl. 700 ms rule, no title/process/handle on the wire, reconnect within / past grace, events on a pool thread), `RemoteViewerConnectionTests` (real SIPSorcery offer SDP, PLI / FIR parsing), `RemoteShareResilienceTests` (fix round 1: invisible names, keep-last still picture, peer lost -> `failed`, 5 s disconnected grace, 404 / not-found on reconnect, 5xx retry, unknown-viewer race, policy turned on while live), `RemoteShareEndingTests` (fix round 2: ended state before peers close on stop / service lost / policy, flush delay, 60 s policy timer), `StillFrameSchedulerTests` (repeat after 100 ms, 2 s heartbeat for remote viewers only, no repeat without held frame / viewers, timer only while watched), `OfferSdpTests`, `TesterLiveStunTests` (gated by `CAPTURE_MANAGER_LIVE_STUN=1`: real STUN, three offers in one process each with srflx), `InviteSignalingClientTests` (real HTTP / WebSocket against a loopback stand-in: JSON body, no Origin, Bearer, refused vs unreachable, close handshake), `AddRemoteShareTests`.

## Run against a local Worker
1. Worker: `cd src/Remote/invite-worker && npm ci && npm run dev` (http://127.0.0.1:8787; see invite-worker.md for why not plain `npx wrangler dev`).
2. App: `set CAPTURE_MANAGER_INVITE_URL=http://127.0.0.1:8787` (optionally `CAPTURE_MANAGER_STUN=...`), then `dotnet run --project src/Presentation/CaptureManager.App` (`Startup.cs` calls `services.AddRemoteShare()`; in a Debug build `CAPTURE_MANAGER_FAKE_INVITE=1` swaps in the fake instead).
3. Pick a window, Invite, copy the link, open it in Chromium (`http://127.0.0.1:8787` is a secure context), type a name, Allow in the app. Measured on one machine: picture 190 to 320 ms after Allow (about 1.9 s for the first viewer of a session, encoder start); Pause blanks it; Stop ends it.
4. Check the log (`%AppData%\andradev-io.capture-manager\logs\capture-manager.log`): only `Invite:` lifecycle lines, no code / name / `a=candidate` / addresses.

## Protocol vector note
Fixed 2026-12-05: `SEAL_TEST_VECTOR.cases[1]` (purpose `offer`) in protocol.ts now has the 17-character plaintext with literal backslash escapes and the matching sealed value; `InviteSealTests` uses the same text. Both sides reproduce both cases.

## Verified / not verified
Final live run 2026-12-05, after two fix rounds, one machine only (local `npm run dev` Worker, real app, headless Edge 158, hardware H.264):
- Moving content: about 82 frames/s, 0.9 Mbps, 0 packets lost. Allow to picture 190 to 320 ms; 1941 ms for the first viewer of a session (encoder start). Offers carry host and srflx candidates.
- Still window: a new viewer gets the picture in 308 to 321 ms; remote viewers get a key frame about every 2.1 s while still; local web viewer gets a key frame 110 ms after connecting and 160 ms after `key`. Resize while still (886x552) handled, no encoder or texture errors in the log.
- Pause: 0 frames and 0 packets to remote and local viewers. Resume with a still window: picture back remotely within 2.2 s, locally in 103 ms.
- Stop to "This share has ended" on the page: 282 ms.
- Worker killed with 5 viewers watching a still window: nobody dropped during the 30 s grace, then the app ended the share. Worker restarted: the app ends the share in at most 3.8 s. When the app ends a share because the service was lost, pages show "Nothing is shared right now" for about 10 to 12 s before "Connection lost" (known-issues 33): the page's 2 s "ended" rule did not fire live.
- Network freeze: 10 s survived; 15 s dropped all viewers with the right texts. Several drops give one combined notice, cleared after Stop. Invite window stays inside the work area.
- Attack script (`.claude/scripts/e2e-invite-live-attack.mjs`): 29 checks pass. 244 .NET tests, 133 Worker tests.
- Real share, 2026-12-08 (owner's report, not observed by an agent): rc1 through the deployed Worker `https://cm.wk.andradev.io` to one friend on a desktop computer, on another network, elsewhere in the same city, browser "probably Firefox" (not confirmed). The picture followed focus between picked windows, no unpicked window was shown, no visible delay, stutter or error.
- Not proven: TURN, blocked UDP, the HKLM policy live (code and unit tests only), a viewer list long enough to scroll, device loss or GPU reset while a frame is held, hybrid-GPU laptops, the app on a non-primary monitor, phones, Safari, Firefox or Chrome confirmed by name. Focus-dependent e2e checks passed in round 1 only (a foreign "Windows Security" dialog held the foreground in the last two runs). Whether Chrome's PLI arrives through `OnReceiveReport` was not checked separately (parsing is unit-tested).
- Candidates found after the 2.5 s limit are not sent (non-trickle by design).
- Open findings: known-issues.md, Invite section (items 33 to 38).
