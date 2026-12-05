// Wire protocol of "Invite" (hand-shake service <-> app <-> viewer page). Types and constants only.
// Source of truth: .claude/plans/remote-invite-design.md ("Wire protocol"). The app's C# side (WP-B) must match
// this file byte for byte: change both and the design doc together.
//
// All WebSocket messages are UTF-8 JSON text frames, one object per frame, discriminated by `t`.
// Unknown `t` or invalid JSON: error `bad-message` and close 4001. Frames over the limit: `too-large` and close 4001.

export const PROTOCOL_VERSION = 1 as const;

// ---------------------------------------------------------------- identifiers (all base64url, no padding)

/** 16 random bytes -> 22 chars. Identifies the share (Durable Object name). In the link path. */
export type ShareCode = string;
/** 16 random bytes -> 22 chars, assigned by the Worker per viewer socket. */
export type ViewerId = string;
/** 32 random bytes -> 43 chars, made by the Worker, returned once to the app. Worker keeps only SHA-256 of it. */
export type PresenterToken = string;
/** 32 random bytes -> 43 chars, made by the app. Only in the link's #fragment: never sent to the Worker. */
export type LinkSecret = string;
/** base64url(nonce(12) || AES-256-GCM ciphertext || tag(16)). See SEAL below. Opaque to the Worker. */
export type Sealed = string;

export const ID_PATTERN = /^[A-Za-z0-9_-]{22}$/;
export const SECRET_PATTERN = /^[A-Za-z0-9_-]{43}$/;

/** Link: `${serviceUrl}/s/${code}#k=${secret}`. */
export const LINK_FRAGMENT_KEY = 'k';

// ---------------------------------------------------------------- end-to-end sealing (app <-> page; Worker cannot read)

export const SEAL = {
  /** key = HKDF-SHA256(ikm = secret bytes, salt = UTF-8(code), info = UTF-8(HKDF_INFO), 32 bytes) -> AES-256-GCM. */
  HKDF_INFO: 'ccm-invite v1',
  NONCE_BYTES: 12,
  TAG_BYTES: 16,
  /** AAD = UTF-8(`${purpose}\n${code}\n${viewerId}`) (LF separators). */
} as const;

export type SealPurpose = 'join' | 'offer' | 'answer';

/** Plaintext of each purpose (UTF-8 JSON). Receivers ignore unknown fields. */
export interface JoinPlaintext { name: string }   // trimmed, 1..NAME_MAX_CHARS, no control chars
export interface OfferPlaintext { sdp: string }    // full SDP, ICE candidates included (no trickle)
export interface AnswerPlaintext { sdp: string }

/** Both sides must reproduce these exactly (unit test in WP-A and WP-B). Plaintext = UTF-8 bytes of the string. */
export const SEAL_TEST_VECTOR = {
  secret: 'AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8', // bytes 00..1f
  code: 'oKGio6SlpqeoqaqrrK2urw',                        // bytes a0..af
  viewerId: 'EBESExQVFhcYGRobHB0eHw',                    // bytes 10..1f
  nonce: 'wMHCw8TFxsfIycrL',                             // bytes c0..cb
  keyHex: 'e0c1fb4760b784a25bcf2a2dd6e199bcff70523ef3843dfac3918300503e3e10',
  cases: [
    { purpose: 'join', plaintext: '{"name":"Ana"}', sealed: 'wMHCw8TFxsfIycrLRHcEjlJWTkYtQ2NtIajKkqIhcgQKP30mu8DG3RJN' },
    // plaintext contains a literal backslash-r backslash-n (JSON escape), 17 characters.
    { purpose: 'offer', plaintext: '{"sdp":"v=0\\r\\n"}', sealed: 'wMHCw8TFxsfIycrLRHcZi08RVl55Pz1QcYlQBHQn5BTq3ogiR47OwA64xxJN' },
  ],
} as const;

// ---------------------------------------------------------------- limits and timeouts (Worker enforces; app and page mirror)

export const LIMITS = {
  NAME_MAX_CHARS: 40,
  MAX_WS_MESSAGE_BYTES: 65_536,
  MAX_JOIN_SEALED_CHARS: 512,
  MAX_SDP_SEALED_CHARS: 49_152,
  CREATE_BODY_MAX_BYTES: 1_024,
  MAX_VIEWERS_MIN: 1,
  MAX_VIEWERS_MAX: 10,
  LIFETIME_SECONDS_MIN: 300,
  LIFETIME_SECONDS_MAX: 28_800,
  /** Viewers waiting for a decision at once, per share. More: error `waiting-full`. */
  MAX_WAITING_PER_SHARE: 10,
  /** Join attempts per share per minute (all addresses). */
  JOIN_ATTEMPTS_PER_SHARE_PER_MINUTE: 30,
  /** Join attempts per address per share per minute (address hashed with a per-share random salt, memory only). */
  JOIN_ATTEMPTS_PER_ADDRESS_PER_MINUTE: 6,
  /** POST /api/shares per address per hour (best effort per isolate locally; rate-limit binding in production). */
  CREATES_PER_ADDRESS_PER_HOUR: 20,
} as const;

export const TIMEOUTS_MS = {
  /** Share created but presenter socket never opened: share discarded. */
  PRESENTER_FIRST_CONNECT: 30_000,
  /** Presenter socket lost: joins answered `presenter-offline` meanwhile; after this the share ends. */
  PRESENTER_RECONNECT_GRACE: 30_000,
  /** Viewer waiting for Allow / Deny. Then `approval-timeout`, presenter gets `left` reason `timeout`. */
  APPROVAL: 120_000,
  /** After Allow, the offer must arrive. Then viewer `failed`, presenter `left` reason `timeout`. */
  OFFER_AFTER_ALLOW: 15_000,
  /** After the offer is forwarded, the answer must arrive. */
  ANSWER_AFTER_OFFER: 30_000,
  /** App and page: not connected this long after the answer -> "could not connect". */
  CONNECT: 10_000,
  /** Both clients send `ping` this often; Worker answers `pong`. */
  PING_INTERVAL: 25_000,
  /** Worker closes a socket with no frame for this long (4010). */
  IDLE_CLOSE: 75_000,
  /** Page and app: ICE gathering wait before sending SDP (non-trickle). */
  ICE_GATHERING_PAGE: 3_000,
  ICE_GATHERING_APP: 2_500,
} as const;

// ---------------------------------------------------------------- HTTP routes

export const ROUTES = {
  /** GET: viewer page (same HTML for every code; does not touch the Durable Object). 404 if code malformed. */
  viewerPage: (code: ShareCode) => `/s/${code}`,
  /** GET upgrade: viewer socket. Origin must equal the Worker's own origin (403 otherwise). */
  viewerSocket: (code: ShareCode) => `/s/${code}/ws`,
  /** POST: create a share. No Origin header allowed (403), JSON body CreateShareRequest. */
  createShare: '/api/shares',
  /** GET upgrade: presenter socket. Header `Authorization: Bearer <presenterToken>`, no Origin header. */
  presenterSocket: (code: ShareCode) => `/api/shares/${code}/presenter`,
  /** GET: 200 text "ok". */
  health: '/healthz',
} as const;

export interface CreateShareRequest {
  v: typeof PROTOCOL_VERSION;
  /** Clamped to LIMITS.MAX_VIEWERS_MIN..MAX. */
  maxViewers: number;
  /** Clamped to LIMITS.LIFETIME_SECONDS_MIN..MAX. */
  lifetimeSeconds: number;
}

/** 201 Created. */
export interface CreateShareResponse {
  code: ShareCode;
  presenterToken: PresenterToken;
  /** Unix time, milliseconds. */
  expiresAt: number;
  /** After clamping. */
  maxViewers: number;
}

/** Non-2xx JSON body of every HTTP route: { error: ErrorCode }. */
export interface HttpErrorBody { error: ErrorCode }

// ---------------------------------------------------------------- error codes and close codes

export type ErrorCode =
  | 'bad-request'        // HTTP 400: body / version / field invalid
  | 'forbidden'          // HTTP 403: Origin rule broken
  | 'unauthorized'       // HTTP 401: presenter token missing or wrong
  | 'not-found'          // HTTP 404 / WS: unknown or malformed share code (also: share already ended and forgotten)
  | 'ended'              // share stopped by the presenter
  | 'expired'            // share lifetime reached
  | 'too-large'          // HTTP 413 / WS frame over limit
  | 'unsupported-media'  // HTTP 415
  | 'rate-limited'       // HTTP 429 / WS: too many attempts
  | 'waiting-full'       // too many viewers waiting for a decision
  | 'share-full'         // Allow refused: maxViewers allowed already
  | 'bad-message'        // WS: invalid JSON, unknown t, field invalid
  | 'not-allowed'        // WS: offer/answer for a viewer not in the right state (never forwarded)
  | 'unknown-viewer'     // WS (presenter): viewerId not connected
  | 'approval-timeout'
  | 'presenter-offline'  // presenter socket down (reconnect grace); try again later
  | 'invalid-link';      // app could not open the sealed join (wrong secret): viewer gets this, presenter UI never sees it

export const CLOSE = {
  NORMAL: 1000,
  ENDED: 4000,        // share ended / expired / presenter replaced by a newer presenter socket
  BAD_MESSAGE: 4001,
  DENIED: 4003,       // denied or removed by the presenter, or invalid-link
  NOT_FOUND: 4004,
  RATE_LIMITED: 4008,
  FULL: 4009,         // waiting-full
  TIMEOUT: 4010,      // idle, approval, offer, answer timeouts
} as const;

// ---------------------------------------------------------------- presenter socket (app <-> Durable Object)

export type PresenterToWorker =
  | { t: 'decision'; viewerId: ViewerId; allow: boolean; reason?: 'invalid-link' } // reason only with allow=false
  | { t: 'offer'; viewerId: ViewerId; sealed: Sealed }   // only after decision allow=true for this viewer
  | { t: 'remove'; viewerId: ViewerId }                   // allowed viewer removed by the presenter
  | { t: 'failed'; viewerId: ViewerId }                   // app gave up connecting (CONNECT timeout)
  | { t: 'end' }                                          // Stop sharing: Worker ends every viewer, forgets the share
  | { t: 'ping' };

export type LeftReason = 'closed' | 'timeout' | 'failed';

export type WorkerToPresenter =
  | { t: 'ready'; code: ShareCode; expiresAt: number; maxViewers: number } // first frame after (re)connect
  | { t: 'join'; viewerId: ViewerId; sealed: Sealed }                     // sealed JoinPlaintext
  | { t: 'answer'; viewerId: ViewerId; sealed: Sealed }                   // sealed AnswerPlaintext
  | { t: 'connected'; viewerId: ViewerId }                                // page reports its peer connection is up (informational)
  | { t: 'left'; viewerId: ViewerId; reason: LeftReason }                 // viewer socket gone / timed out / page gave up
  | { t: 'error'; code: ErrorCode; viewerId?: ViewerId }                  // a presenter message was refused
  | { t: 'ended'; reason: 'expired' | 'replaced' }                        // then close 4000
  | { t: 'pong' };

// ---------------------------------------------------------------- viewer socket (page <-> Durable Object)

export type ViewerToWorker =
  | { t: 'join'; sealed: Sealed }       // once, after `hello`
  | { t: 'answer'; sealed: Sealed }     // once, after `offer`
  | { t: 'connected' }                  // peer connection reached `connected`
  | { t: 'failed' }                     // page gave up (CONNECT timeout); Worker tells presenter `left` reason `failed`
  | { t: 'ping' };

export type WorkerToViewer =
  | { t: 'hello'; v: typeof PROTOCOL_VERSION; viewerId: ViewerId } // first frame
  | { t: 'waiting' }                    // join forwarded to the presenter
  | { t: 'allowed' }                    // presenter allowed; offer follows
  | { t: 'denied' }                     // then close 4003
  | { t: 'offer'; sealed: Sealed }      // sealed OfferPlaintext
  | { t: 'removed' }                    // then close 4003
  | { t: 'failed' }                     // app gave up connecting
  | { t: 'ended'; reason: 'ended' | 'expired' } // then close 4000
  | { t: 'error'; code: ErrorCode }     // then close with the matching CLOSE code when fatal
  | { t: 'pong' };

// ---------------------------------------------------------------- data channel (app -> page, peer to peer)

/** Data channel label. */
export const STATE_CHANNEL = 'state';
/** The only message on the data channel. Nothing else (no title, process, handle) ever reaches a viewer. */
export interface ViewState { show: boolean; paused: boolean }

/** H.264 format line the app offers (constrained baseline, as in the proof). */
export const H264_FMTP = 'level-asymmetry-allowed=1;packetization-mode=1;profile-level-id=42e01f';
export const DEFAULT_STUN = 'stun:stun.cloudflare.com:3478';
