import { AttemptWindow, KeyedAttemptLimiter } from '../attemptLimiter';
import { toBase64Url } from '../base64url';
import {
  CLOSE, LIMITS, TIMEOUTS_MS,
  type ErrorCode, type LeftReason, type PresenterToWorker, type ShareCode,
  type ViewerToWorker, type WorkerToPresenter, type WorkerToViewer,
} from '../protocol';
import { constantTimeEquals, randomId, sha256 } from '../secrets';
import { parsePresenterFrame, parseViewerFrame } from './messages';
import { Peer } from './peer';
import { Timer } from './timer';

export interface ShareConfig {
  code: ShareCode;
  tokenHash: Uint8Array;
  expiresAt: number;
  lifetimeMs: number;
  maxViewers: number;
  timeoutScale: number;
}

type ViewerState = 'connected' | 'waiting' | 'allowed' | 'offered' | 'answered';
type PresenterPeer = Peer<WorkerToPresenter>;

interface ViewerSession {
  readonly id: string;
  readonly peer: Peer<WorkerToViewer>;
  readonly addressKey: string;
  readonly phase: Timer;
  readonly idle: Timer;
  state: ViewerState;
}

interface PresenterSession {
  readonly peer: PresenterPeer;
  readonly idle: Timer;
}

const MINUTE_MS = 60_000;
// Local to the Worker (not in protocol.ts): a viewer socket must send `join` this long after `hello`, and only this many
// sockets per share may be connected without having joined. They stop a code-only stranger from holding sockets open.
const JOIN_DEADLINE_MS = 10_000;
const MAX_UNJOINED_PER_SHARE = 20;
const SEATED_STATES: readonly ViewerState[] = ['allowed', 'offered', 'answered'];

const CLOSE_CODE_FOR_ERROR: Partial<Record<ErrorCode, number>> = {
  'bad-message': CLOSE.BAD_MESSAGE,
  'too-large': CLOSE.BAD_MESSAGE,
  'rate-limited': CLOSE.RATE_LIMITED,
  'waiting-full': CLOSE.FULL,
  'share-full': CLOSE.FULL,
  'approval-timeout': CLOSE.TIMEOUT,
  'invalid-link': CLOSE.DENIED,
  'not-found': CLOSE.NOT_FOUND,
};

/** All state of one share. Lives in memory only; `dispose` leaves nothing behind. */
export class Share {
  private presenter: PresenterSession | null = null;
  private readonly viewers = new Map<string, ViewerSession>();
  private readonly lifetime: Timer;
  private readonly presenterAbsence: Timer;
  private readonly addressSalt = randomId(16);
  private readonly shareJoins = new AttemptWindow(LIMITS.JOIN_ATTEMPTS_PER_SHARE_PER_MINUTE, MINUTE_MS);
  private readonly addressJoins = new KeyedAttemptLimiter(LIMITS.JOIN_ATTEMPTS_PER_ADDRESS_PER_MINUTE, MINUTE_MS);
  private disposed = false;

  constructor(private readonly config: ShareConfig, private readonly onDisposed: () => void) {
    this.lifetime = this.newTimer();
    this.presenterAbsence = this.newTimer();
    this.lifetime.start(config.lifetimeMs, () => this.expire());
    this.presenterAbsence.start(TIMEOUTS_MS.PRESENTER_FIRST_CONNECT, () => this.endForViewers('ended'));
  }

  async acceptsToken(token: string): Promise<boolean> {
    return constantTimeEquals(await sha256(token), this.config.tokenHash);
  }

  async addressKey(address: string): Promise<string> {
    return toBase64Url(await sha256(this.addressSalt + address));
  }

  attachPresenter(socket: WebSocket): void {
    const session: PresenterSession = { peer: new Peer(socket), idle: this.newTimer() };
    const previous = this.presenter;
    this.presenter = session;
    this.presenterAbsence.clear();
    if (previous) this.replacePresenter(previous);

    session.peer.send({ t: 'ready', code: this.config.code, expiresAt: this.config.expiresAt, maxViewers: this.config.maxViewers });
    session.peer.onFrame((data) => this.onPresenterFrame(session, data));
    session.peer.onGone(() => this.onPresenterGone(session));
    this.restartPresenterIdle(session);
  }

  attachViewer(socket: WebSocket, addressKey: string): void {
    const peer = new Peer<WorkerToViewer>(socket);
    if (this.countIn('connected') >= MAX_UNJOINED_PER_SHARE) {
      peer.send({ t: 'error', code: 'waiting-full' });
      peer.close(CLOSE.FULL);
      return;
    }
    const viewer: ViewerSession = {
      id: randomId(16), peer, addressKey,
      phase: this.newTimer(), idle: this.newTimer(), state: 'connected',
    };
    this.viewers.set(viewer.id, viewer);
    viewer.phase.start(JOIN_DEADLINE_MS, () => this.dropViewer(viewer, CLOSE.TIMEOUT, 'timeout'));
    viewer.peer.send({ t: 'hello', v: 1, viewerId: viewer.id });
    viewer.peer.onFrame((data) => this.onViewerFrame(viewer, data));
    viewer.peer.onGone(() => this.dropViewer(viewer, CLOSE.NORMAL, 'closed'));
    this.restartViewerIdle(viewer);
  }

  // ------------------------------------------------------------ presenter side

  private onPresenterFrame(session: PresenterSession, data: unknown): void {
    if (this.presenter !== session) return;
    this.restartPresenterIdle(session);
    const parsed = parsePresenterFrame(data);
    if (!parsed.ok) {
      session.peer.send({ t: 'error', code: parsed.code });
      session.peer.close(CLOSE.BAD_MESSAGE);
      this.onPresenterGone(session);
      return;
    }
    this.handlePresenterMessage(session, parsed.message);
  }

  private handlePresenterMessage(session: PresenterSession, message: PresenterToWorker): void {
    switch (message.t) {
      case 'decision': return this.decide(message);
      case 'offer': return this.forwardOffer(message);
      case 'remove': return this.removeViewer(message.viewerId);
      case 'failed': return this.viewerGaveUp(message.viewerId);
      case 'end': return this.endByPresenter(session);
      case 'ping': return session.peer.send({ t: 'pong' });
    }
  }

  private decide(message: Extract<PresenterToWorker, { t: 'decision' }>): void {
    const viewer = this.viewerInState(message.viewerId, 'waiting');
    if (!viewer) return;
    if (!message.allow) return this.refuse(viewer, message.reason);
    if (this.seatedCount() >= this.config.maxViewers) return this.tellPresenter('share-full', viewer.id);

    viewer.state = 'allowed';
    viewer.peer.send({ t: 'allowed' });
    viewer.phase.start(TIMEOUTS_MS.OFFER_AFTER_ALLOW, () => this.phaseExpired(viewer));
  }

  private refuse(viewer: ViewerSession, reason: 'invalid-link' | undefined): void {
    viewer.peer.send(reason === 'invalid-link' ? { t: 'error', code: 'invalid-link' } : { t: 'denied' });
    this.dropViewer(viewer, CLOSE.DENIED);
  }

  /** Rule 1, second lock: an offer reaches a viewer only after Allow for that very viewer. */
  private forwardOffer(message: Extract<PresenterToWorker, { t: 'offer' }>): void {
    const viewer = this.viewerInState(message.viewerId, 'allowed');
    if (!viewer) return;
    viewer.state = 'offered';
    viewer.peer.send({ t: 'offer', sealed: message.sealed });
    viewer.phase.start(TIMEOUTS_MS.ANSWER_AFTER_OFFER, () => this.phaseExpired(viewer));
  }

  private removeViewer(viewerId: string): void {
    const viewer = this.knownViewer(viewerId);
    if (!viewer) return;
    viewer.peer.send({ t: 'removed' });
    this.dropViewer(viewer, CLOSE.DENIED);
  }

  private viewerGaveUp(viewerId: string): void {
    const viewer = this.knownViewer(viewerId);
    if (!viewer) return;
    viewer.peer.send({ t: 'failed' });
    this.dropViewer(viewer, CLOSE.NORMAL);
  }

  private endByPresenter(session: PresenterSession): void {
    session.idle.clear();
    session.peer.close(CLOSE.NORMAL);
    this.endForViewers('ended');
  }

  private onPresenterGone(session: PresenterSession): void {
    if (this.presenter !== session) return;
    session.idle.clear();
    session.peer.close(CLOSE.NORMAL);
    this.presenter = null;
    this.presenterAbsence.start(TIMEOUTS_MS.PRESENTER_RECONNECT_GRACE, () => this.endForViewers('ended'));
  }

  private replacePresenter(previous: PresenterSession): void {
    previous.idle.clear();
    previous.peer.send({ t: 'ended', reason: 'replaced' });
    previous.peer.close(CLOSE.ENDED);
  }

  private viewerInState(viewerId: string, required: ViewerState): ViewerSession | null {
    const viewer = this.knownViewer(viewerId);
    if (viewer && viewer.state !== required) {
      this.tellPresenter('not-allowed', viewerId);
      return null;
    }
    return viewer;
  }

  private knownViewer(viewerId: string): ViewerSession | null {
    const viewer = this.viewers.get(viewerId);
    if (!viewer) this.tellPresenter('unknown-viewer', viewerId);
    return viewer ?? null;
  }

  private tellPresenter(code: ErrorCode, viewerId: string): void {
    this.presenter?.peer.send({ t: 'error', code, viewerId });
  }

  private restartPresenterIdle(session: PresenterSession): void {
    session.idle.start(TIMEOUTS_MS.IDLE_CLOSE, () => {
      session.peer.close(CLOSE.TIMEOUT);
      this.onPresenterGone(session);
    });
  }

  // ------------------------------------------------------------ viewer side

  private onViewerFrame(viewer: ViewerSession, data: unknown): void {
    if (!this.viewers.has(viewer.id)) return;
    this.restartViewerIdle(viewer);
    const parsed = parseViewerFrame(data);
    if (!parsed.ok) return this.failViewer(viewer, parsed.code);
    this.handleViewerMessage(viewer, parsed.message);
  }

  private handleViewerMessage(viewer: ViewerSession, message: ViewerToWorker): void {
    switch (message.t) {
      case 'join': return this.join(viewer, message.sealed);
      case 'answer': return this.relayAnswer(viewer, message.sealed);
      case 'connected': return this.relayConnected(viewer);
      case 'failed': return this.viewerFailed(viewer);
      case 'ping': return viewer.peer.send({ t: 'pong' });
    }
  }

  private join(viewer: ViewerSession, sealed: string): void {
    if (viewer.state !== 'connected') return this.failViewer(viewer, 'bad-message');
    const refusal = this.joinRefusal(viewer);
    if (refusal) return this.failViewer(viewer, refusal);

    viewer.state = 'waiting';
    this.presenter?.peer.send({ t: 'join', viewerId: viewer.id, sealed });
    viewer.peer.send({ t: 'waiting' });
    viewer.phase.start(TIMEOUTS_MS.APPROVAL, () => this.phaseExpired(viewer));
  }

  private joinRefusal(viewer: ViewerSession): ErrorCode | null {
    // The per-address gate comes first and refusals that never reach the presenter do not spend the per-share budget.
    if (!this.addressJoins.record(viewer.addressKey)) return 'rate-limited';
    if (!this.presenter) return 'presenter-offline';
    if (this.countIn('waiting') >= LIMITS.MAX_WAITING_PER_SHARE) return 'waiting-full';
    if (this.seatedCount() >= this.config.maxViewers) return 'share-full';
    return this.shareJoins.record(Date.now()) ? null : 'rate-limited';
  }

  private relayAnswer(viewer: ViewerSession, sealed: string): void {
    if (viewer.state !== 'offered') return this.failViewer(viewer, 'bad-message');
    viewer.state = 'answered';
    viewer.phase.clear();
    this.presenter?.peer.send({ t: 'answer', viewerId: viewer.id, sealed });
  }

  private relayConnected(viewer: ViewerSession): void {
    if (viewer.state !== 'answered') return this.failViewer(viewer, 'bad-message');
    this.presenter?.peer.send({ t: 'connected', viewerId: viewer.id });
  }

  private viewerFailed(viewer: ViewerSession): void {
    if (!SEATED_STATES.includes(viewer.state)) return this.failViewer(viewer, 'bad-message');
    this.dropViewer(viewer, CLOSE.NORMAL, 'failed');
  }

  private failViewer(viewer: ViewerSession, code: ErrorCode): void {
    viewer.peer.send({ t: 'error', code });
    this.dropViewer(viewer, CLOSE_CODE_FOR_ERROR[code] ?? CLOSE.NORMAL, 'closed');
  }

  private phaseExpired(viewer: ViewerSession): void {
    if (viewer.state === 'waiting') viewer.peer.send({ t: 'error', code: 'approval-timeout' });
    else viewer.peer.send({ t: 'failed' });
    this.dropViewer(viewer, CLOSE.TIMEOUT, 'timeout');
  }

  private restartViewerIdle(viewer: ViewerSession): void {
    viewer.idle.start(TIMEOUTS_MS.IDLE_CLOSE, () => this.dropViewer(viewer, CLOSE.TIMEOUT, 'timeout'));
  }

  /** Forgets the viewer and closes its socket. Tells the presenter only when the presenter did not cause it. */
  private dropViewer(viewer: ViewerSession, closeCode: number, leftReason?: LeftReason): void {
    if (!this.viewers.delete(viewer.id)) return;
    viewer.phase.clear();
    viewer.idle.clear();
    viewer.peer.close(closeCode);
    if (leftReason && viewer.state !== 'connected') {
      this.presenter?.peer.send({ t: 'left', viewerId: viewer.id, reason: leftReason });
    }
  }

  private countIn(state: ViewerState): number {
    let count = 0;
    for (const viewer of this.viewers.values()) if (viewer.state === state) count++;
    return count;
  }

  private seatedCount(): number {
    return SEATED_STATES.reduce((total, state) => total + this.countIn(state), 0);
  }

  // ------------------------------------------------------------ ending

  private expire(): void {
    if (this.presenter) {
      this.presenter.peer.send({ t: 'ended', reason: 'expired' });
      this.presenter.peer.close(CLOSE.ENDED);
    }
    this.endForViewers('expired');
  }

  private endForViewers(reason: 'ended' | 'expired'): void {
    for (const viewer of [...this.viewers.values()]) {
      viewer.peer.send({ t: 'ended', reason });
      this.dropViewer(viewer, CLOSE.ENDED);
    }
    this.dispose();
  }

  private dispose(): void {
    if (this.disposed) return;
    this.disposed = true;
    this.lifetime.clear();
    this.presenterAbsence.clear();
    this.presenter?.idle.clear();
    this.presenter = null;
    this.onDisposed();
  }

  private newTimer(): Timer {
    return new Timer(this.config.timeoutScale);
  }
}
