# Design: Invite (parts A, C, E, F of remote-invite.md)

Status: **built 2026-12-05 on branch `feat/remote-invite`** (not merged, not released, Worker not deployed). Code wins where this
design and the code differ; differences are listed under "As built". Plan and rules: [remote-invite.md](remote-invite.md).
As-built docs: [docs/invite.md](../docs/invite.md) (app), [docs/invite-worker.md](../docs/invite-worker.md) (Worker, page, deploy).
Out of this round: part B (remote encoder profile), TURN relay, real Cloudflare deployment, site text.

## As built (2026-12-05)
Deviations from the sections below, accepted at integration:
- `IFocusBridge.SharedViewState` + event `SharedViewStateChanged` (raised before the `_started` check). `IVideoStream` got
  `SetRemoteViewerCount` and `IsShowingPicture` (capture running and delivered a frame).
- View state: `show = !paused && (focused || app is showing a picture || frame encoded < 700 ms ago)`. The extra term: keep-last /
  fixed-window with a still window produce no frames and must not blank viewers.
- `Microsoft.Extensions.DependencyInjection` (+ `.Abstractions`) raised 9.0.0 -> 10.0.11: SIPSorcery 10.0.21 needs it.
- Offers wait (<= 2.5 s) for gathering complete and, with STUN configured, a server-reflexive candidate; late candidates are
  appended to the SDP; IPv6 link-local and unique-local candidates dropped. Reason: SIPSorcery reports srflx after
  `setLocalDescription` on every peer but the first and leaves it out of the local description.
- A watcher whose connection is lost is reported to the service with `failed{viewerId}` and raised through `ViewerConnectFailed`
  with `Status = Watching` (never-connected viewers: `Status = Connecting`). Peer `disconnected` is tolerated 5 s.
- Reconnect stops at once (`ServiceLost`) on HTTP 404 / 401 or `error not-found|unauthorized|ended|expired` instead of `ready`
  (Worker restarted: rooms are memory only). Policy is re-checked on every join (turned on while live -> share ends `DisabledByPolicy`).
- Worker, local to `src/room/share.ts` (not in protocol.ts): a viewer socket must send `join` within 10 s of `hello`
  (`JOIN_DEADLINE_MS`, close 4010) and at most 20 sockets per share may be connected without having joined (`MAX_UNJOINED_PER_SHARE`,
  then `waiting-full`, 4009). Per-address join limit checked before the per-share budget. A join when `maxViewers` are already
  seated gets `share-full` (4009) without reaching the presenter.
- Worker env `TIMEOUT_SCALE` multiplies every timeout (tests use 0.05; not set in `wrangler.toml`). `.npmrc` `legacy-peer-deps=true`.
- Page statistics line behind `?debug=1` (not `?stats=1`). Page STUN is `DEFAULT_STUN`, fixed in code (app's is configurable).
- `SEAL_TEST_VECTOR` offer case corrected: plaintext is 17 characters with a literal backslash-r backslash-n; sealed value changed.
- Oversize frame = `too-large` (close 4001), not `bad-message`.
- UI: Invite button in the status bar, owned `Invite` window (link, Copy, time left, viewer list), separate top-level `Join request`
  prompt, tray items; DEBUG-only `FakeRemoteShareService` behind `CAPTURE_MANAGER_FAKE_INVITE=1`. `Startup.cs` calls `AddRemoteShare()`.
- Fix round 2: `VideoStreamService` holds a GPU copy of the last captured frame and re-encodes it as a key frame 100 ms after an
  unanswered key-frame request, and every 2 s while an Invite viewer watches a still window (`StillFrameScheduler`; Windows Graphics
  Capture sends nothing for unchanged content). The copy runs for every captured frame, also with no viewer (small GPU cost).
- Every end (user, expiry, policy, service lost) first sends `{"show":false,"paused":false}` on each data channel and waits 150 ms
  so SIPSorcery flushes it, then closes peers. Policy re-read on every join and every 60 s while live.
- Page: once the hand-shake socket is gone, only the peer `connectionState` decides (failed / closed, or disconnected > 5 s);
  frames are never a signal. "Ended" vs "connection lost" uses `show:false` within 2 s before the peer closed (did not fire live
  after a lost service: known-issues 33).
- UI: drops close together are one combined notice ("Fay, Gus and 1 more"), cleared when the share ends; the Invite window is
  clamped to the monitor's work area and its list scrolls.
- Tested live on one machine only, two fix rounds, last run 2026-12-05 (results in docs/invite.md): Allow to picture 190 to
  320 ms (1.9 s for the first viewer), about 82 frames/s, still window picture in about 0.3 s, Stop to "ended" 282 ms. Not tested:
  another network, blocked UDP, the HKLM policy live, phones, Firefox, Safari, a deployed Worker. Open findings: known-issues 33 to 38.

## Components
| Component | Where | Role |
|---|---|---|
| `IRemoteShareService` / `RemoteShareService` | `Domain/Interfaces`, `Domain/Remote` | Share life (Off/Starting/Live/Reconnecting/Stopping), viewers, approval, expiry, policy gate. UI binds to the interface only |
| `InviteSignalingClient` (internal) | `Domain/Remote` | The one outgoing WebSocket to the Durable Object; `POST /api/shares`; reconnect within grace; ping |
| `RemoteViewerConnection` (internal) | `Domain/Remote` | One SIPSorcery `RTCPeerConnection`: H.264 send-only track, data channel `state`, PLI/FIR -> key frame |
| `InviteSeal` (internal) | `Domain/Remote` | HKDF + AES-256-GCM seal/open (same as `protocol.ts` SEAL) |
| `RegistryRemoteSharePolicy` | `Domain/Remote` | `IRemoteSharePolicy` over HKLM (`RemoteSharePolicyKeys`) |
| Worker + `ShareRoom` Durable Object | `src/Remote/invite-worker` | HTTP routes, viewer page, one DO per share code, relays sealed blobs, rate limits, timeouts. Memory only |
| Viewer page | same Worker (`/s/<code>`) | Name form, waiting, `<video>`, states; opens sealed offer, seals answer |
| WPF UI | `Presentation/...App` | Invite button + link/copy/time left, join prompt, viewer list, Stop sharing, status bar, tray, settings |

## Data flow
`CaptureService -> VideoStreamService.FrameEncoded (EncodedFrame, Annex-B)` -> `RemoteShareService` (one sender loop, latest-wins
queue, never blocks the encoder thread) -> `RemoteViewerConnection.SendVideo(durationRtp90k, accessUnit)` per Watching viewer -> UDP
DTLS-SRTP -> browser `<video>`. `FocusBridgeService` keeps only its loopback viewers; remote viewers never touch it.
View state: `CapturedWindows` calls `IFocusBridge.Publish/PublishBlurred/PublishPaused` exactly as today; the bridge raises
`SharedViewState(Focused, Paused)` (no title/process/handle) whether or not its port opened; `RemoteShareService` reduces it to
`{show = !paused && (focused || frame encoded < 700 ms ago), paused}` (POC rule; covers keep-last / fixed-window fallbacks) and
sends it on the data channel when it changes and on channel open. Pause = same call path as local viewers (rule 5).
Encoder demand: `IVideoStream.SetRemoteViewerCount(n)` (n = Connecting + Watching); encoder runs while local + remote > 0.
Key frames: on viewer `connected` (immediate), on PLI/FIR from any viewer through `RequestLimiter(1 s)`.

## One viewer joining
1. App: Invite -> `POST /api/shares {v,maxViewers,lifetimeSeconds}` -> `{code, presenterToken, expiresAt}`; app makes 32-byte
   secret; opens `wss://svc/api/shares/<code>/presenter` (Bearer token) -> `ready`. Link = `svc/s/<code>#k=<secret>`. State Live.
2. Browser opens link -> static page (no DO call, so link previews do nothing). Missing/malformed `#k` -> "link not valid".
3. User types name, "Ask to join" -> page opens `/s/<code>/ws` -> `hello{viewerId}` -> page sends `join{sealed(name)}`.
4. DO: rate limits, waiting cap -> forwards `join{viewerId,sealed}` to presenter; viewer gets `waiting`.
5. App opens seal (fail -> `decision allow:false reason:invalid-link`, never shown); name checked -> `JoinRequested` -> prompt.
6. Deny -> `decision allow:false` -> viewer `denied`, close 4003. Allow (refused locally if full) -> `decision allow:true` ->
   DO (re-checks maxViewers) -> viewer `allowed`; app creates peer, offer, gathers ICE <= 2.5 s, `offer{viewerId,sealed(sdp)}`.
   DO forwards an offer only to a viewer it marked allowed (rule 1, enforced twice).
7. Page opens sealed offer (fail -> "link not valid"), answers, gathers <= 3 s, `answer{sealed}` -> DO -> app opens seal,
   `setRemoteDescription`. Both start a 10 s connect timer.
8. ICE + DTLS direct. Connected -> app key frame, state on channel; page sends `connected`. Timer fires -> app `failed` + local
   `ViewerConnectFailed`; page shows "could not connect, ask the presenter to share the app window in a meeting tool".
9. Viewer WS stays open for the session: `removed` / `ended` arrive through it; WS closed -> presenter `left` -> app closes peer.
Stop sharing: app closes all peers, sends `end`, closes socket; DO sends `ended` to all, closes, drops all memory.

## Key decisions
- Durable Object per share code (`idFromName(code)`), in-memory state only, non-hibernating WebSockets: nothing stored, gone with the share.
- Worker generates code (128 bit) and presenter token (256 bit, only SHA-256 kept): the service, not a client, guarantees entropy.
- Link secret in `#fragment`, made by the app: browsers never send fragments, so the Worker never has it (no logs, no Referer).
- Join, offer and answer sealed end to end (HKDF-SHA256 + AES-256-GCM, AAD = purpose/code/viewerId): Worker sees neither names nor
  SDP (IP addresses), cannot swap DTLS fingerprints passively, cannot replay one viewer's blob to another or as another purpose.
- Presenter socket: Bearer token header + "no Origin header" rule: browsers cannot set the header and always send Origin.
- Non-trickle ICE (full SDP once): fewer messages, POC-proven; costs <= 3 s on join.
- Viewer socket kept for the whole session: reliable removed/ended signal without adding fields to the `{show,paused}` channel.
- Service URL from `CAPTURE_MANAGER_INVITE_URL`; default is a `.invalid` placeholder (never resolves); https required except loopback.
- Policy HKLM `SOFTWARE\Policies\Codescovery\CaptureManager` DWORD `DisableInvite`=1: under `Policies`, so users cannot write it.
- Rejected: secret in path/query (sent to Worker, logged, previewed); app-generated codes (client chooses entropy); KV/D1 storage
  (persists); hibernation API (needs serialized state); WebSocket video relay (Worker would see video); `allow everyone`.

## Threat notes (who can do what)
- **Stranger with the full link** (chat preview bot, forwarded message): gets the page. Without running JS and typing a name, nothing.
  With JS: a join the presenter sees by name and must Allow. Cannot reach the offer before Allow. Secret in fragment or path does
  not matter here: the approval is the gate (rule 1).
- **Stranger with only the code** (Worker log leak, shoulder surfing the path): joins are sealed with the secret; the app drops
  them silently as `invalid-link`; DO rate limits (6/min/address, 30/min/share, 10 waiting) cap the noise. Cannot present: no token.
- **Stranger guessing**: 128-bit code, 256-bit token, 256-bit secret. `/s/<code>` for an unknown code returns the same page;
  WS gets `not-found`. No enumeration signal beyond that.
- **Worker operator, passive** (logs, Cloudflare dashboards): sees code, timings, counts, sealed blobs, client IPs at network level
  (not logged by us). Not names, not SDP, not video, not the secret.
- **Worker operator, active**: can serve a page that exfiltrates the fragment and then MITM the DTLS. Not defended in v1
  (would need a short fingerprint shown in the app and on the page). Documented in known-issues at integration.
- **Approved viewer**: video + `{show,paused}`, presenter's public IP (WebRTC). Removed at any time; Stop ends all.
- **Local**: nothing listens; only outgoing HTTPS/WSS to the configured service and UDP to STUN / approved viewers after Allow.

## Wire protocol
Exact types, constants, test vector: `src/Remote/invite-worker/src/protocol.ts` (authoritative; C# mirrors it). Summary:

**Ids** (base64url, no padding): code 16 B (22 chars), viewerId 16 B (22), presenterToken 32 B (43), secret 32 B (43).
**Link**: `{serviceUrl}/s/{code}#k={secret}`.
**Seal**: key = HKDF-SHA256(ikm=secret bytes, salt=UTF-8(code), info=UTF-8(`ccm-invite v1`), 32 B); AES-256-GCM, 12-byte random
nonce, 16-byte tag, AAD = UTF-8(`{purpose}\n{code}\n{viewerId}`), output base64url(nonce||ciphertext||tag). Purposes `join`
(`{"name"}`), `offer`, `answer` (`{"sdp"}`); plaintext UTF-8 JSON, unknown fields ignored. Test vector (both sides unit-test it):
secret bytes 00..1f, code bytes a0..af = `oKGio6SlpqeoqaqrrK2urw`, viewerId bytes 10..1f = `EBESExQVFhcYGRobHB0eHw`, nonce c0..cb,
key `e0c1fb47...503e3e10`; join `{"name":"Ana"}` -> `wMHCw8TFxsfIycrLRHcEjlJWTkYtQ2NtIajKkqIhcgQKP30mu8DG3RJN`.
Offer case (17-character plaintext with literal backslash escapes): see protocol.ts.

**HTTP routes** (Worker). Every response: `Cache-Control: no-store`, `Referrer-Policy: no-referrer`, `X-Content-Type-Options: nosniff`.
| Route | Rules | Result |
|---|---|---|
| `GET /s/{code}` | code `^[A-Za-z0-9_-]{22}$` else 404; does not touch the DO | viewer HTML, CSP `default-src 'none'; script-src 'self'; style-src 'self'; connect-src 'self' <ws(s) origin>; media-src 'self' blob:; img-src 'self' data:; base-uri 'none'; form-action 'none'; frame-ancestors 'none'`, `X-Robots-Tag: noindex` |
| `GET /s/{code}/ws` | upgrade; `Origin` must equal Worker origin (403) | viewer socket; errors as `error` + close |
| `POST /api/shares` | no `Origin` (403); `application/json` (415); body <= 1 KiB (413); `v`=1 (400); 20/h/address (429) | 201 `CreateShareResponse` |
| `GET /api/shares/{code}/presenter` | upgrade; no `Origin` (403); `Authorization: Bearer` matches (401, constant time); unknown/ended (404) | presenter socket; a newer presenter socket replaces the older (`ended reason replaced`, 4000) |
| `GET /healthz` | | 200 `ok` |
Errors: JSON `{error: ErrorCode}`. Anything else 404.

**Presenter -> Worker**: `decision{viewerId,allow,reason?}`, `offer{viewerId,sealed}`, `remove{viewerId}`, `failed{viewerId}`, `end`, `ping`.
**Worker -> Presenter**: `ready{code,expiresAt,maxViewers}`, `join{viewerId,sealed}`, `answer{viewerId,sealed}`, `connected{viewerId}`,
`left{viewerId,reason: closed|timeout|failed}`, `error{code,viewerId?}`, `ended{reason: expired|replaced}`, `pong`.
**Viewer -> Worker**: `join{sealed}` (once, after hello), `answer{sealed}` (once, after offer), `connected`, `failed`, `ping`.
**Worker -> Viewer**: `hello{v,viewerId}`, `waiting`, `allowed`, `denied`, `offer{sealed}`, `removed`, `failed`, `ended{reason}`, `error{code}`, `pong`.
**Data channel** `state` (app -> page): `{"show":bool,"paused":bool}` only.
**Viewer state machine in DO**: `connected-socket -> waiting (join) -> allowed (decision) -> offered (offer) -> answered (answer)`;
`denied/removed/left` terminal. Offer accepted only in `allowed`; answer only in `offered`; second join/answer = `bad-message`.
No `join` within 10 s of `hello` -> close 4010; at most 20 unjoined sockets per share; join with `maxViewers` seated -> `share-full`.
**Error codes**: bad-request, forbidden, unauthorized, not-found, ended, expired, too-large, unsupported-media, rate-limited,
waiting-full, share-full, bad-message, not-allowed, unknown-viewer, approval-timeout, presenter-offline, invalid-link.
**Close codes**: 1000 normal, 4000 ended/expired/replaced, 4001 bad message / too large, 4003 denied/removed/invalid-link,
4004 not found, 4008 rate limited, 4009 waiting full / share full / too many unjoined sockets, 4010 timeout (idle, join, approval).
**Limits**: name 40 chars; WS frame 64 KiB; sealed join 512 chars; sealed SDP 48 KiB; maxViewers 1..10 (default 5); lifetime
300..28800 s (default 7200); waiting 10/share; joins 30/min/share and 6/min/address/share (address hashed with a per-share random
salt, memory only).
**Timeouts**: presenter first connect 30 s; presenter reconnect grace 30 s (joins get `presenter-offline`); approval 120 s; offer
after allow 15 s; answer after offer 30 s; connect 10 s (app and page); ping every 25 s, idle close 75 s; lifetime (DO alarm via
`setTimeout`, plus app timer: whichever first).
**Logging (Worker)**: no SDP, sealed blobs, IPs, names, codes, tokens; at most counters/event names. `observability` off in wrangler.toml.

## C# contract (landed, compiles)
- `Domain/Interfaces/IRemoteShareService.cs`, `Domain/Interfaces/IRemoteSharePolicy.cs`
- `Domain/Remote/RemoteShareModels.cs` (enums `RemoteShareState`, `RemoteShareEndReason`, `RemoteShareStartError`,
  `RemoteViewerStatus`, `RemoteDecisionResult`; records `RemoteShareInfo`, `RemoteViewer`, `RemoteJoinRequest`,
  `RemoteShareStartResult`, `SharedViewState`), `Domain/Remote/RemoteShareOptions.cs`, `Domain/Remote/RemoteSharePolicyKeys.cs`
- `AppSettings` + `InviteViewerLimit = 5`, `InviteLinkLifetimeMinutes = 120` (appended, defaults keep old settings.json valid).
- C# wire DTOs mirror `protocol.ts` names in camelCase (`JsonSerializerDefaults.Web`); WP-B owns them (internal).

## Hot spots (one owner each)
| File | Owner |
|---|---|
| `Domain/...Domain.csproj` (SIPSorcery 10.0.21) | WP-B |
| `Domain/Extensions/ServiceConfiguration.cs` (`AddRemoteShare()`) | WP-B |
| `IFocusBridge` + `FocusBridgeService` (raise `SharedViewState`), `IVideoStream` + `VideoStreamService` (`SetRemoteViewerCount`) | WP-B |
| `Presentation/.../Startup.cs`, `App.xaml.cs`, `Tray/*`, `Windows/*`, `Themes/*` | WP-C |
| Line `services.AddRemoteShare();` in `Startup.cs` (replaces WP-C's DEBUG fake registration) | orchestrator at integration |
| `src/Remote/invite-worker/**` (except `src/protocol.ts` changes: architect sign-off) | WP-A |
| `.github/workflows/ci.yml` (job: Node 22, `npm ci && npm test` in `src/Remote/invite-worker`) | orchestrator at integration |
| `.sln` | nobody (no new .NET project) |
| Docs: `.claude/docs/architecture-map.md`, `web-ui.md`, `decisions.md`, `known-issues.md`, `README.md` + `README.pt-BR.md` (admin policy, IP note), `docs/README` index, roadmap, third-party notice (new `THIRD-PARTY-NOTICES.md`, SIPSorcery: BSD-3 plus a use restriction, known-issues 21) | orchestrator at integration, from each WP's notes. New doc `.claude/docs/invite.md`: WP-B writes app side, WP-A appends a Worker section in its own file `.claude/docs/invite-worker.md` |

## Work packages

### WP-A: Hand-shake Worker and viewer page
- Stack / task: TypeScript, Cloudflare Workers + Durable Objects, wrangler 4, vitest with `@cloudflare/vitest-pool-workers` (Miniflare); esbuild for the page script -> skills: none for Workers; repository conventions (`src/Web` TS style), `design-philosophy` + `DESIGN.md` for the page.
- Goal: the Worker and viewer page of the wire protocol above, runnable with `wrangler dev` on `127.0.0.1:8787`.
- Owns: `src/Remote/invite-worker/**` (package.json, package-lock.json, wrangler.toml, tsconfig, `src/index.ts`, `src/shareRoom.ts`, `src/viewer/**`, `public/**` or inlined assets, `test/**`, `.gitignore` for `.wrangler/`, generated assets), `.claude/docs/invite-worker.md`. `src/protocol.ts` is read-only (change requests to the architect/orchestrator).
- Contracts used: `src/protocol.ts` (all types, LIMITS, TIMEOUTS_MS, CLOSE, ROUTES, SEAL, SEAL_TEST_VECTOR), this doc.
- Depends on: nothing (fake presenter in tests = a WebSocket client in vitest).
- Acceptance criteria:
  - (AC1, AC2) Full hand-shake in a vitest: create share, presenter socket, viewer socket, join forwarded, `waiting`; offer before
    `decision allow` is refused with `not-allowed` and never reaches the viewer; allow -> offer -> answer relayed; deny -> `denied`
    + 4003; `end` -> every viewer `ended` + 4000, then viewer socket for that code gets `not-found`.
  - (AC5) Expiry: lifetime reached -> `ended expired` both sides; maxViewers enforced on `decision allow` (`share-full`).
  - (AC8) Waiting cap 10 (`waiting-full`), join rate limits, presenter auth (no/wrong token 401, Origin present 403, browser-style
    Origin on create 403), no `console.log` of payloads (test spies on console), no `storage.put` (test asserts storage empty).
  - (AC3) Worker never parses sealed fields; page renders only `{show,paused}` from the data channel.
  - Seal: `SEAL_TEST_VECTOR` reproduced (seal with fixed nonce, open) in vitest.
  - Page states: name form, waiting, denied, connecting, picture, paused, nothing shared, removed, ended, could not connect (10 s),
    link not valid (no/malformed `#k`, open fails, invalid-link), full, try later (rate-limited, presenter-offline). Works in
    Chromium on `http://127.0.0.1:8787` (secure context). Stats line only with `?stats=1`.
- Out of scope: deployment, custom domain, TURN, site text, any C#.
- Verify with: `cd src/Remote/invite-worker && npm ci && npm test && npx tsc --noEmit && npx wrangler dev --ip 127.0.0.1 --port 8787` (then `curl -X POST -H "content-type: application/json" -d '{"v":1,"maxViewers":5,"lifetimeSeconds":600}' http://127.0.0.1:8787/api/shares`).

### WP-B: Domain sender
- Stack / task: C# .NET 10, SIPSorcery 10.0.21, ClientWebSocket, System.Security.Cryptography (HKDF, AesGcm), xUnit -> skills: `develop:dotnet8` (adapt to .NET 10).
- Goal: `RemoteShareService : IRemoteShareService` and its internals; policy; options from env; DI; unit tests.
- Owns: `Domain/Remote/**` (new files; contract files above are read-only except adding members agreed with the architect),
  `Domain/Extensions/ServiceConfiguration.cs`, `Domain/...Domain.csproj`, `IFocusBridge.cs` + `FocusBridgeService.cs` (only: raise
  `SharedViewState` event/property on Publish/PublishBlurred/PublishPaused before the `_started` check), `IVideoStream.cs` +
  `VideoStreamService.cs` (only: `SetRemoteViewerCount`, run while local + remote > 0), `src/Tests/.../Remote/**`, `.claude/docs/invite.md`.
- Contracts used: `IRemoteShareService`, `IRemoteSharePolicy`, models, `RemoteShareOptions`, `AppSettings.Invite*`, `protocol.ts`.
- Depends on: nothing to build; WP-A's Worker for the manual end-to-end run.
- Acceptance criteria:
  - (AC6) Constructing / resolving the service opens no socket, no listener, no DNS; first network call is in `StartAsync`.
  - (AC2) Offer is created only inside `Allow`; unit test with a fake signaling client: no `offer` frame before `decision allow`.
  - (AC3) Only `{show,paused}` goes on the data channel; unit test that the serialized state has exactly those two keys; no title,
    process or handle anywhere in remote code (`SharedViewState` has none).
  - (AC4) Paused -> `{show:false,paused:true}` sent to every open channel (reducer unit tests incl. keep-last frames-arriving rule).
  - (AC5) Secret 32 B from `RandomNumberGenerator`, new per share; expiry timer stops the share (`Expired`); viewer limit from
    settings clamped 1..10; `Allow` returns `ShareFull` at the limit; handshake 30 s and connect 10 s timeouts free the slot and raise
    `ViewerConnectFailed` (fake clock: `TimeProvider`).
  - (AC7) `RegistryRemoteSharePolicy` reads HKLM only; `StartAsync` returns `DisabledByPolicy` and `IsAvailable` is false.
  - Seal/open reproduces `SEAL_TEST_VECTOR`; tampered blob / wrong purpose / wrong viewerId fails; bad join -> `invalid-link` decision, no `JoinRequested`.
  - Key frames: PLI/FIR (SIPSorcery RTCP feedback event; verify the offer carries `a=rtcp-fb:96 nack pli` / `ccm fir`, add if not)
    -> `RequestKeyFrame` through `RequestLimiter`; immediate on connected.
  - Service URL: env var, https or loopback http only, placeholder -> `ServiceNotConfigured`. STUN from env, default Cloudflare.
  - Presenter socket lost -> `Reconnecting`, reconnect with backoff (1, 2, 4, 8 s) within 30 s, else stop (`ServiceLost`).
  - No log line contains link, secret, token, code, SDP, names or IPs (AppLog privacy rule, logging.md).
  - (AC9) `dotnet build ... -p:SkipWebBuild=true` and `dotnet test` green, 81 old tests + new ones.
- Out of scope: second encoder (part B), TURN, UI, Worker.
- Verify with: `dotnet build src/Codescovery.CaptureManager.sln -p:SkipWebBuild=true`; `dotnet test src/Codescovery.CaptureManager.sln --filter "FullyQualifiedName~Remote"`; manual: `wrangler dev` + `CAPTURE_MANAGER_INVITE_URL=http://127.0.0.1:8787` + a tiny console harness or the integrated app.

### WP-C: WPF UI
- Stack / task: WPF/XAML, C#, MaterialDesign + `Themes/Theme.xaml` styles -> skills: `develop:dotnet8`, `design-philosophy`; follow `DESIGN.md`.
- Goal: Invite controls, join prompt, viewer list, Stop sharing, status bar + tray state, settings, policy-hidden UI.
- Owns: `Presentation/CodescoveryCaptureManager.App/**` (Startup.cs, Windows/*, Tray/*, Themes/*, new `Remote/*` views and a
  `#if DEBUG` `FakeRemoteShareService` used when `CAPTURE_MANAGER_FAKE_INVITE=1`), `.claude/scripts/e2e-invite.ps1` (UI Automation).
- Contracts used: `IRemoteShareService`, models, `AppSettings.InviteViewerLimit` / `InviteLinkLifetimeMinutes`, `RemoteShareOptions` ranges.
- Depends on: contracts only. Registers the DEBUG fake in `Startup.cs`; orchestrator swaps in `services.AddRemoteShare()`.
- Acceptance criteria:
  - (AC7) `IsAvailable == false` -> no Invite button, no tray item, no settings section.
  - (AC1) Invite -> busy state -> link shown with Copy and time left (mm:ss, updates each second); start errors shown in plain words
    per `RemoteShareStartError` (placeholder URL -> "Invite service not configured").
  - Join prompt non-modal, one per request, shows the name as untrusted text ("says they are"), Allow / Deny; Allow disabled with
    "viewer limit reached" when full; prompt closes if the viewer leaves (Changed).
  - Viewer list with status (waiting / connecting / watching) and Remove; `ViewerConnectFailed` -> "<name> could not connect (10 s).
    Their network may block direct connections: share this app window in a meeting tool instead."
  - Status bar and tray while Live: "Shared by link: N watching", Stop sharing (ends all; confirm not needed). Reconnecting shown.
  - Settings: viewer limit (1..10) and link lifetime (5..480 min) saved to `AppSettings`, applied on the next share.
  - All event handlers marshal to the Dispatcher; app exit calls `StopAsync(AppClosing)` (bounded wait <= 2 s).
  - UI text mentions that viewers learn your public IP address (WebRTC).
- Out of scope: Domain code, Worker, README text (give notes to the orchestrator).
- Verify with: `dotnet build src/Codescovery.CaptureManager.sln -p:SkipWebBuild=true`; run with `CAPTURE_MANAGER_FAKE_INVITE=1` and
  drive the fake (join, allow, deny, remove, stop); `pwsh .claude/scripts/e2e-invite.ps1`.

## Integration (orchestrator)
1. Merge WP-B, then WP-C, then WP-A. 2. `Startup.cs`: replace fake registration with `services.AddRemoteShare();` (keep fake only
under `#if DEBUG` + env var). 3. CI job for the Worker. 4. Docs listed under hot spots, decisions entry, known-issues (active-operator
MITM, no TURN, 80 fps / 4 Mbps until part B), roadmap status. 5. Third-party notice. 6. Full build + tests + one manual run against `wrangler dev`.

## Risks for the tester
- Byte mismatch app <-> page in seal (base64url padding, HKDF salt/info, AAD separators): test vector on both sides; then real run.
- Offer before approval: send a forged `offer` for a waiting viewer from a scripted presenter socket; must not reach the page.
- Presenter impersonation: open the presenter WS from a browser (Origin), without/with wrong token, with the token of another share.
- Link previews: fetch `/s/<code>` with curl, no join must appear in the app.
- Stop sharing: viewer picture must stop within ~1 s; reloading the link must say ended/not valid; Worker memory empty.
- Pause during watch: blank immediately; resume: picture back within ~1 s (key frame). Keep-last and fixed-window fallbacks.
- Expiry (set lifetime to 5 min), viewer limit (set 1, second Allow refused), waiting cap, rate limit (7 joins in a minute).
- Connect timeout: block UDP (Windows firewall rule for the app) -> both sides show "could not connect" in ~10 s, slot freed.
- Viewer tab closed / network lost: viewer removed from the list; encoder stops when no local or remote viewer remains.
- Worker restart mid-share: app goes Reconnecting, watchers keep the picture, after 30 s share ends with ServiceLost.
- Policy: set `HKLM\SOFTWARE\Policies\Codescovery\CaptureManager\DisableInvite`=1 (admin) -> no button; also check HKCU is ignored.
- Names: 40+ chars, emoji, RTL override, control chars, HTML: shown as plain text, truncated/refused consistently on both sides.
- Logs: grep the app log and `wrangler dev` output for the code, secret, token, names, `a=candidate`, IP addresses: none.
- Nothing before Invite: `netstat -ano` for the app shows only the loopback bridge; no DNS for the service until Invite.
- Encoder thread not blocked: 5 viewers, local web viewer fps unchanged (stream rig).
- SIPSorcery + `Microsoft.Extensions.*` 9.0.0 version conflicts at restore; SIPSorcery's own logging must not dump SDP into AppLog.
