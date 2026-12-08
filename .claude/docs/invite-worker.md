# Invite hand-shake Worker and viewer page

Code: `src/Remote/invite-worker/`. Design and wire protocol: [remote-invite-design.md](../plans/remote-invite-design.md) and `src/Remote/invite-worker/src/protocol.ts` (authoritative, read-only for the Worker package; the C# side mirrors it).
The app side of Invite lives in `invite.md` (written by the Domain package).

## What it is
A Cloudflare Worker with one Durable Object (`ShareRoom`) per share code. It does three things:
1. Creates shares (`POST /api/shares`): makes the 128-bit code and the 256-bit presenter token, keeps only the SHA-256 of the token.
2. Serves the viewer page (`GET /s/{code}`) and its two assets. The page never asks the Durable Object, so link previews (chat apps) create nothing.
3. Relays the hand-shake between the presenter app and each viewer page over WebSockets. Names, offers and answers arrive **sealed** (HKDF-SHA256 + AES-256-GCM with a secret that only lives in the link's `#k=` fragment), so the Worker never sees a name or an SDP. It never sees video: that flows peer to peer.

Rule 1 of the privacy promise is enforced here a second time: an `offer` is forwarded only to a viewer the presenter has allowed (`decision allow:true` for that very viewer id); otherwise the presenter gets `error not-allowed` and the viewer gets nothing.

## Routes
| Route | Notes |
|---|---|
| `GET /healthz` | 200 `ok` |
| `POST /api/shares` | No `Origin` (403), 20 per hour per address (429), `application/json` (415), body <= 1 KiB (413), `v` = 1 and numeric fields (400). 201 `{code, presenterToken, expiresAt, maxViewers}` |
| `GET /s/{code}` | Code must match `^[A-Za-z0-9_-]{22}$` else 404. Static HTML, strict CSP, no Durable Object call |
| `GET /assets/viewer.js`, `/assets/viewer.css` | Page script and style (same origin, no inline code anywhere) |
| `GET /s/{code}/ws` | Viewer socket. `Origin` must equal the Worker's own origin (403). Unknown or ended share: `error not-found`, close 4004 |
| `GET /api/shares/{code}/presenter` | Presenter socket. No `Origin` (403), `Authorization: Bearer <token>` compared in constant time against the stored hash (401), unknown or ended share (404). A newer presenter socket replaces the older one (`ended replaced`, 4000) |

Every response carries `Cache-Control: no-store`, `Referrer-Policy: no-referrer`, `X-Content-Type-Options: nosniff`. The page adds `X-Robots-Tag: noindex` and the CSP (`default-src 'none'; script-src 'self'; style-src 'self'; connect-src 'self' <ws origin>; media-src 'self' blob:; img-src 'self' data:; base-uri 'none'; form-action 'none'; frame-ancestors 'none'`).

## Layout
| Path | Content |
|---|---|
| `src/index.ts` | Router; adds the base headers; exports `ShareRoom` |
| `src/createShare.ts` | `POST /api/shares` rules and the per-address creation limiter (in the isolate's memory) |
| `src/room/shareRoom.ts` | The Durable Object: `/init`, `/presenter`, `/viewer` (internal URLs, only reachable through the Worker), token check |
| `src/room/share.ts` | All state of one share and the rules: viewer state machine, caps, rate limits, timeouts, ending |
| `src/room/messages.ts` | Validation of every incoming frame (size, JSON, `t`, field types). Sealed fields are checked for alphabet and length only, never opened |
| `src/viewer/` | The page: `seal.ts` (crypto), `state.ts` (pure reducer), `texts.ts`, `link.ts`, `serverMessage.ts`, `index.html`, `style.css`, `page/` (DOM code: socket, WebRTC peer, rendering, `?debug=1` statistics) |
| `scripts/build-viewer.mjs` | esbuild: bundles the page into `src/generated/viewerAssets.ts` (git-ignored, rebuilt by `npm test` and `npm run dev`) |
| `test/` | vitest with `@cloudflare/vitest-pool-workers` |

Viewer state machine inside the room: `connected -> waiting (join) -> allowed (decision) -> offered (offer) -> answered (answer)`; denied, removed, left, failed and timed-out viewers are forgotten. Offer only in `allowed`, answer only in `offered`; a second join or answer is `bad-message` (close 4001). A frame over 64 KiB or a sealed value over its limit is `too-large` (close 4001).

## Viewer page
States: link not valid, name form, waiting for approval, denied, connecting, picture, paused, nothing shared, share ended, removed, could not connect (10 s after the answer, or the app gave up, with the advice to share the app window in a meeting tool), share full, try later (rate limited, presenter offline, no answer, service connection lost). The status text sits in an `aria-live` region; the name form has a label and an error message; layout works at 360 px. Plain `<video autoplay muted playsinline>` with `jitterBufferTarget = 0` when the browser has it. `?debug=1` shows a statistics line (size, fps, bitrate, loss, jitter, dropped).
Names: control, bidi-control (U+202A-202E, U+2066-2069, U+200E, U+200F, U+061C) and zero-width (U+200B-200D, U+2060, U+FEFF) characters are stripped, the result is trimmed, and an empty result is refused in the form like an empty name; the cleaned name is what is sealed (the app applies the same rule).
Failure after the picture was shown (peer connection failed, or the presenter's app sent `failed{viewerId}` because it lost the peer) shows "Connection lost" with an "Ask to join again" button back to the name form; before the first picture it stays "Could not connect" with the meeting-tool advice. "You were removed" is only for `removed`. If the hand-shake socket closes while watching, the picture stays and a notice "Connection to the share service lost" appears. From then on only the peer connection decides: `connectionState` `failed` or `closed`, or `disconnected` for more than 5 s, shows the end; frames are never used as a signal (a still window sends none) and the page never closes a healthy peer by itself. When the peer ends after the socket was already lost, the page cannot tell an ended share from a dropped network: it shows "Connection lost - This share has ended or the connection was lost." with the retry button, or "This share has ended" when the app's last data-channel message was `show: false` less than 2 s before the peer closed. Live (2026-12-05) that 2 s rule never fired when the app ended a share after losing the service: the browser noticed the closed peer only after the ICE consent timeout plus the 5 s grace, so pages showed "Nothing is shared right now" for about 10 to 12 s, then "Connection lost" (known-issues 33). On a normal Stop the socket is still up and the page showed "This share has ended" 282 ms after Stop. A retry that gets `not-found`, `ended` or `expired` shows "This share has ended"; so does a mistyped or unknown code (known-issues 34); "This link is not valid" is kept for a missing or malformed link and for a sealed offer that does not open.
The page renders only `{show, paused}` from the data channel `state`; anything else on it is ignored.

## Run and test locally
Needs Node 22. From `src/Remote/invite-worker`:
```bash
npm ci
npm test                 # builds the page, then vitest (workerd, Miniflare)
npx tsc --noEmit         # Worker + tests
npm run typecheck        # the above plus the page code with DOM types (tsconfig.viewer.json)
npm run dev              # builds the page, then wrangler dev on http://127.0.0.1:8787 (scripts/dev.mjs)
curl -X POST -H "content-type: application/json" -d '{"v":1,"maxViewers":5,"lifetimeSeconds":600}' http://127.0.0.1:8787/api/shares
```
`.npmrc` sets `legacy-peer-deps=true`: npm 10 cannot resolve vitest's optional peers otherwise. The tests set `TIMEOUT_SCALE=0.05` (every timeout is multiplied by it: 120 s approval takes 6 s, a 300 s lifetime takes 15 s). The variable is a development knob only; `wrangler.toml` does not set it and production runs at scale 1. `npm run dev` starts wrangler with `--persist-to` pointing at a fresh folder in the system temp directory and `WRANGLER_LOG_PATH` inside it, and deletes the folder when the server stops (Ctrl+C). After a hard kill the folder stays; the next `npm run dev` first removes every real folder named `invite-worker-dev-*` directly inside the temp directory (links are never followed). Plain `npx wrangler dev` would keep share codes (Miniflare Durable Object names), request traces and logs under `.wrangler/state` in the package folder (git-ignored, but on disk): prefer `npm run dev`, or delete `.wrangler` afterwards. `.wrangler/tmp` only holds the code bundle. `wrangler dev` prints its own request lines (including paths) to your terminal; that is the tool, not the Worker, and it does not exist in production because `observability` is off.
`@cloudflare/vitest-pool-workers` is deprecated upstream in favour of `@cloudflare/vitest-plugin`; it is kept because the work package named it.

## What it stores and logs
- Stores nothing durable: no Durable Object storage call, no KV, no D1, no R2, no alarm API. A share lives in the memory of its Durable Object (`Share`) and `dispose` drops everything. After the share ends, the code answers `not-found`. Tests assert the storage is empty and grep the sources.
- Per-address join counting uses a hash of the address with a per-share random salt, in memory only. The creation limiter keys on the raw address in the isolate's memory (not persisted, forgotten after an hour).
- Logs nothing: no `console` call anywhere (test), `observability` disabled in `wrangler.toml` (test). No SDP, sealed blob, address, name, code or token is ever written.

## Limits and timeouts
From `protocol.ts` (`LIMITS`, `TIMEOUTS_MS`): name 40 characters (page), frame 64 KiB, sealed join 512 characters, sealed SDP 48 KiB, `maxViewers` 1..10 (default 5 set by the app), lifetime 300..28800 s, 10 viewers waiting, 30 joins per minute per share, 6 per minute per address per share, 20 creations per hour per address. Timeouts: presenter first connect 30 s, reconnect grace 30 s (joins get `presenter-offline`), approval 120 s, offer after allow 15 s, answer after offer 30 s, ping 25 s, idle close 75 s, share lifetime.
A viewer socket must send `join` within 10 s of `hello` (else close 4010), and at most 20 sockets per share may be connected without having joined (the 21st gets `waiting-full`, close 4009); both constants live in `src/room/share.ts`, not in `protocol.ts`. The per-address join limit is checked first; joins refused for presenter-offline, waiting cap or share full do not spend the per-share budget, but junk joins from many addresses that do reach the presenter still do.
A viewer who joins when `maxViewers` are already allowed gets `error share-full` (close 4009) immediately, without bothering the presenter.

## Deploy (GitHub workflow, started by hand)
1. Workflow `.github/workflows/deploy-invite-worker.yml` (added 2026-12-05): manual start only (`workflow_dispatch`, Actions tab or `gh workflow run "deploy invite worker" --ref main`), refuses any ref but `main`, then `npm ci`, type check, tests, `npx wrangler deploy` with the wrangler version from `package-lock.json`. It needs the repository secrets `CLOUDFLARE_API_TOKEN` (Workers edit on the account) and `CLOUDFLARE_ACCOUNT_ID`; both are set (2026-12-05, by the owner) and it stops with a clear message when one is missing. No push ever deploys. First run 2026-12-05 (run 47587514912): green, token rights sufficient for a `workers.dev` deploy.
2. Address: `https://cm.wk.andradev.io` (owner's choice, 2026-12-05), set in `wrangler.toml` as `routes = [{ pattern = "cm.wk.andradev.io", custom_domain = true }]` with `workers_dev = false`. The deploy creates the DNS record and the certificate; it needs the zone `andradev.io` on the deploying account and a token that may edit Workers routes on that zone. **Live since 2026-12-05** (run 47588900813): the viewer page answers 200 there; TLS started working about 2.5 minutes after the deploy (certificate issue time). The earlier `workers.dev` address now answers 404. The first deploy applied the migration `v1` that declares `ShareRoom`. By hand instead: `npm ci && npm test`, `npx wrangler login`, `npx wrangler deploy`.
3. The viewer page and the Worker share one origin, which the Origin rule needs: keep one public address.
4. The app defaults to that origin (`RemoteShareOptions.DefaultServiceUrl`); `CAPTURE_MANAGER_INVITE_URL` overrides it (local Worker, another deployment).
5. Rate limiting in production: the per-address creation limiter is per isolate (best effort). For a hard limit add Cloudflare's rate limiting rules on `POST /api/shares` in the dashboard.
6. Keep `observability` disabled; do not enable Logpush or tail consumers.

## Known limits
- An active operator can serve a page that steals the fragment and then man-in-the-middles the DTLS (documented in the design; not defended in v1).
- No TURN: viewers behind networks that block direct UDP show "could not connect".
- A viewer socket that connects and never joins is closed after 10 s (`JOIN_DEADLINE_MS`), and at most 20 such sockets per share are accepted (`MAX_UNJOINED_PER_SHARE`).
- The page's STUN server is `DEFAULT_STUN` from protocol.ts, fixed in code (no Worker variable).
- Deployed to Cloudflare at `https://cm.wk.andradev.io` (2026-12-05). One real share ran through the deployed Worker (rc1, 2026-12-08, owner's report: one viewer on another network; invite.md). Otherwise run with `wrangler dev` (live run with the real app and headless Edge 158 on one machine, 2026-12-05: results in invite.md), vitest (133 tests) and the attack script (29 checks).
- The start-up sweep of `invite-worker-dev-*` folders also deletes the folder of a second dev server that is still running (from reading the code, not run; known-issues 38). Open items for the whole feature: known-issues.md, Invite section.
