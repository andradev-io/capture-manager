# Invite (share by link): app side

Design and wire protocol: [../plans/remote-invite-design.md](../plans/remote-invite-design.md). Authoritative wire types: `src/Remote/invite-worker/src/protocol.ts`. Worker side: `invite-worker.md` (WP-A).

## Components (`Domain/Remote`)
| Type | Role |
|---|---|
| `RemoteShareService` (internal, `IRemoteShareService`) | Share life Off -> Starting -> Live (<-> Reconnecting) -> Stopping -> Off; viewers (Waiting / Connecting / Watching); approval; timers; frame sender; view state. One lock (`_gate`), never held while calling out. Events go through one background queue (in order, never on the caller's thread) |
| `InviteSignalingClient` (internal, `IInviteTransport`) | `POST /api/shares` (HttpClient, no redirects, no cookies, 15 s) and the presenter WebSocket (`Authorization: Bearer`, no Origin header, 64 KiB frames, completes the close handshake). Created lazily: nothing on the network before `StartAsync` |
| `RemoteViewerConnection` (internal, `IRemotePeer`) | One SIPSorcery `RTCPeerConnection` per allowed viewer: H.264 send-only track (PT 96, fmtp `level-asymmetry-allowed=1;packetization-mode=1;profile-level-id=42e01f`), data channel `state`, non-trickle offer after ICE gathering (<= 2.5 s). RTCP PSFB PLI / FIR (`OnReceiveReport`) -> `KeyFrameRequested`. SIPSorcery's offer already carries `a=rtcp-fb:96 nack pli` and `ccm fir` (checked by a test) |
| `InviteSeal` (internal) | HKDF-SHA256 + AES-256-GCM, exactly `SEAL` in protocol.ts; reproduces `SEAL_TEST_VECTOR` (see "Protocol vector note") |
| `ViewerNameSanitizer` | Name shown to the presenter: control chars, bidi overrides / isolates / marks, zero-width space, BOM removed; whitespace collapsed; <= 40 UTF-16 chars cut on whole characters; markup kept as literal text. Nothing readable left = join refused as `invalid-link` |
| `ViewStateReducer` | `{show = !paused && (focused || frame encoded < 700 ms ago), paused}`: the only thing on the data channel |
| `RegistryRemoteSharePolicy` (public, `IRemoteSharePolicy`) | HKLM 64-bit view only, read on every check; `IMachinePolicyReader` seam for tests |
| `InviteProtocol`, `InviteServiceAddress` | Constants, wire DTOs (camelCase, `JsonSerializerDefaults.Web`, nulls omitted), URL checks and builders |

Hooks outside `Remote/` (narrow): `IFocusBridge.SharedViewState` + `SharedViewStateChanged` (raised by `Publish` / `PublishBlurred` / `PublishPaused` before the `_started` check, so remote viewers follow pause and focus even when the local port did not open; no title, process or handle), `IVideoStream.SetRemoteViewerCount` (encoder runs while local + remote > 0).

DI: `services.AddRemoteShare()` (needs `AddFocusBridge` and `AddProfiles`): options from the environment, `RegistryRemoteSharePolicy`, one `RemoteShareService` singleton. Resolving it opens nothing.

## Flow (app)
1. `StartAsync`: policy -> URL check -> `POST /api/shares {v:1,maxViewers,lifetimeSeconds}` -> 32 random bytes (`RandomNumberGenerator`, new per share) -> presenter socket -> waits for `ready` (10 s, else `ServiceRefused`) -> Live. Link `{service}/s/{code}#k={secret}`. Expiry = min(service `expiresAt`, now + lifetime).
2. `join`: sealed name opened with the secret (purpose `join`, AAD code + viewerId). Failure, bad JSON or empty name -> `decision allow:false reason:invalid-link`, logged as "join refused", no `JoinRequested`.
3. `Allow`: refused (`ShareFull`) when Connecting + Watching >= limit. Else Connecting, `decision allow:true`, only then the peer is created and the sealed offer sent. Handshake timer 30 s from Allow.
4. `answer`: opened (purpose `answer`) and applied; connect timer 10 s. Timeout, bad answer or a failed peer -> `failed{viewerId}` to the service, slot freed, `ViewerConnectFailed`.
5. Connected -> Watching, key frame now, current state on the data channel. Lost while watching -> `remove{viewerId}` (frees the service slot).
6. `Deny` -> `decision allow:false`. `Remove` -> peer closed + `remove`. `left` from the service -> peer closed.
7. `StopAsync(reason)` (idempotent): peers closed, `end`, socket closed (2 s bound), state Off, `LastEndReason`.

Frames: `FrameEncoded` (encoder thread) only stores the frame in a latest-wins slot and signals; one sender loop per share calls `SendVideo(duration, accessUnit)` on watching peers. Duration = elapsed time at 90 kHz, clamped 1..90000 (first frame 3000). A key frame overtaken by a delta frame triggers a (limited) key frame request. Browser PLI / FIR -> `RequestKeyFrame` through `RequestLimiter` (1 s). Picture shown again after hidden -> one limited key frame request.

View state: recomputed on `SharedViewStateChanged` (on a pool thread) and every 200 ms (for the 700 ms frame rule); sent only when it changes, plus on channel open / connect.

Reconnect: socket lost -> Reconnecting (watchers keep watching; `Allow`/`Deny` return `NotLive`, `Remove` works locally) -> retries after 1, 2, 4, 8, 8 ... s, each needing `ready` -> Live. Nothing within `ReconnectGrace` (30 s) -> Stop `ServiceLost`. Service `ended expired` -> `Expired`; `ended replaced` -> `ServiceRefused`. Ping every 25 s.

## Settings, environment, policy
| What | Where | Default / range |
|---|---|---|
| Viewer limit | `AppSettings.InviteViewerLimit` | 5, clamped 1..10 (also by the service's answer) |
| Link lifetime | `AppSettings.InviteLinkLifetimeMinutes` | 120, clamped 5..480 |
| Service URL | `CAPTURE_MANAGER_INVITE_URL` | placeholder `https://invite.capture-manager.invalid/` -> `ServiceNotConfigured`. https required, http only on loopback; no query, fragment or user info; `.invalid` hosts refused |
| STUN | `CAPTURE_MANAGER_STUN` (comma list, only `stun:` kept) | `stun:stun.cloudflare.com:3478` |
| Policy | HKLM `SOFTWARE\Policies\Codescovery\CaptureManager` DWORD `DisableInvite` = 1 | `IsAvailable` false, `StartAsync` -> `DisabledByPolicy`. HKCU ignored |

Timeouts (from `RemoteShareOptions`): connect 10 s, handshake 30 s, ICE gathering 2.5 s, reconnect grace 30 s, key frame requests 1/s, ping 25 s.

## What is logged
Lifecycle lines prefixed `Invite:` (share live with limit and minutes, someone asks to join, join refused, viewer watching N, could not connect + reason word, removed, left, lost, reconnecting / reconnected, ended + reason, service error code from the closed protocol set). Never: link, code, secret, token, viewer ids, names, SDP, ICE candidates, IP addresses. SIPSorcery's own logging is not wired to `AppLog`.

## Tests (`Tests/.../Remote`)
`InviteSealTests` (vector, wrong secret / purpose / code / viewer id, tampered, malformed, limit), `ViewerNameSanitizerTests`, `RemoteShareBasicsTests` (reducer, policy seam, options, URL rules, wire names, RTP duration), `RemoteShareServiceTests` (fake transport, fake peers, `ManualTimeProvider`: nothing before start, policy, start errors, link shape, clamping, secret per share, stop, expiry, ping, join / bad seal / hostile names, no offer before Allow, ShareFull, deny, remove, left, connect + handshake timeout, key frame limiter, frames, view state incl. 700 ms rule, no title/process/handle on the wire, reconnect within / past grace, events on a pool thread), `RemoteViewerConnectionTests` (real SIPSorcery offer SDP, PLI / FIR parsing), `InviteSignalingClientTests` (real HTTP / WebSocket against a loopback stand-in: JSON body, no Origin, Bearer, refused vs unreachable, close handshake), `AddRemoteShareTests`.

## Run against a local Worker
1. Worker (WP-A): `cd src/Remote/invite-worker && npm ci && npx wrangler dev --ip 127.0.0.1 --port 8787`.
2. App: `set CAPTURE_MANAGER_INVITE_URL=http://127.0.0.1:8787` (optionally `CAPTURE_MANAGER_STUN=...`), then `dotnet run --project src/Presentation/CodescoveryCaptureManager.App` (needs `services.AddRemoteShare()` in `Startup.cs` and the WP-C UI).
3. Pick a window, Invite, copy the link, open it in Chromium (`http://127.0.0.1:8787` is a secure context), type a name, Allow in the app. Expect the picture within ~3 s; Pause blanks it; Stop ends it.
4. Check the log (`%AppData%\CodescoveryCaptureManager\logs\capture-manager.log`): only `Invite:` lifecycle lines, no code / name / `a=candidate` / addresses.

## Protocol vector note
In `protocol.ts` `SEAL_TEST_VECTOR.cases[1]` (purpose `offer`) the listed `sealed` value is the seal of the 15-char plaintext with a real CR LF (`{"sdp":"v=0` CR LF `"}`), while its `plaintext` field is written with escaped backslashes (17 chars of text; the comment says 18). The join case and the key match exactly. The C# test uses the CR LF text; protocol.ts needs fixing by its owner (one of plaintext / sealed / comment).

## Not verified here
- A live browser session (needs the WP-A Worker and the WP-C UI): picture, PLI arriving from Chrome through SIPSorcery's `OnReceiveReport`, data channel open timing, ICE through NAT.
- Late ICE candidates: the offer is the local description after gathering completes or 2.5 s; candidates found later are not sent (non-trickle by design).
