import { ROUTES, TIMEOUTS_MS, type WorkerToViewer } from '../../protocol';
import type { InviteLink } from '../link';
import { SealOpenError, deriveSealKey, openOfferSdp, sealAnswerSdp, sealName } from '../seal';
import type { ViewerEvent } from '../state';
import { ViewerPeer } from './peer';
import { Signaling } from './signaling';
import { watchStalledFrames } from './stall';
import { watchStats } from './stats';

export interface SessionOptions {
  link: InviteLink;
  name: string;
  video: HTMLVideoElement;
  /** Element for the `?debug=1` statistics line; null when debugging is off. */
  statsLine: HTMLElement | null;
  emit(event: ViewerEvent): void;
}

/** One visit: opens the socket, seals the name, opens the offer, seals the answer, runs the peer. */
export class Session {
  private readonly signaling: Signaling;
  private readonly key: Promise<CryptoKey>;
  private viewerId = '';
  private peer: ViewerPeer | null = null;
  private connectTimer: ReturnType<typeof setTimeout> | null = null;
  private queue: Promise<void> = Promise.resolve();
  private stopStallWatch: (() => void) | null = null;

  constructor(private readonly options: SessionOptions) {
    this.key = deriveSealKey(options.link.secret, options.link.code);
    this.signaling = new Signaling(socketUrl(options.link.code), {
      onMessage: (message) => this.enqueue(message),
      onClosed: () => this.socketClosed(),
    });
  }

  close(): void {
    this.stopStallWatch?.();
    this.clearConnectTimer();
    this.peer?.close();
    this.signaling.close();
  }

  /** Keeps a healthy peer connection alive, but notices when its frames stop arriving with nobody left to tell us why. */
  private socketClosed(): void {
    this.options.emit({ type: 'socket-closed' });
    if (this.peer) this.stopStallWatch = watchStalledFrames(this.peer.connection, () => this.options.emit({ type: 'frames-stalled' }));
  }

  // Messages are handled one at a time, in arrival order, because handling `hello` and `offer` awaits crypto.
  private enqueue(message: WorkerToViewer): void {
    this.queue = this.queue.then(() => this.handle(message)).catch(() => this.options.emit({ type: 'connect-timeout' }));
  }

  private async handle(message: WorkerToViewer): Promise<void> {
    switch (message.t) {
      case 'hello': return this.sendJoin(message.viewerId);
      case 'offer': return this.answer(message.sealed);
      case 'pong': return;
      default: this.options.emit({ type: 'server', message });
    }
  }

  private async sendJoin(viewerId: string): Promise<void> {
    this.viewerId = viewerId;
    const sealed = await sealName(await this.key, this.options.link.code, viewerId, this.options.name);
    this.signaling.send({ t: 'join', sealed });
  }

  private async answer(sealedOffer: string): Promise<void> {
    const { code } = this.options.link;
    const key = await this.key;
    let offerSdp: string;
    try {
      offerSdp = await openOfferSdp(key, code, this.viewerId, sealedOffer);
    } catch (error) {
      if (error instanceof SealOpenError) return this.options.emit({ type: 'link-rejected' });
      throw error;
    }
    const peer = this.createPeer();
    const answerSdp = await peer.answerOffer(offerSdp);
    this.signaling.send({ t: 'answer', sealed: await sealAnswerSdp(key, code, this.viewerId, answerSdp) });
    this.connectTimer = setTimeout(() => this.connectTimedOut(), TIMEOUTS_MS.CONNECT);
  }

  private createPeer(): ViewerPeer {
    const peer = new ViewerPeer(this.options.video, {
      onConnected: () => this.peerConnected(),
      onLost: () => this.peerLost(),
      onViewState: (state) => this.options.emit({ type: 'channel', state }),
    });
    if (this.options.statsLine) watchStats(peer.connection, this.options.statsLine);
    this.peer = peer;
    return peer;
  }

  private peerConnected(): void {
    this.clearConnectTimer();
    this.signaling.send({ t: 'connected' });
    this.options.emit({ type: 'peer-connected' });
  }

  private peerLost(): void {
    if (this.connectTimer !== null) this.signaling.send({ t: 'failed' });
    this.clearConnectTimer();
    this.options.emit({ type: 'peer-lost' });
  }

  private connectTimedOut(): void {
    this.connectTimer = null;
    this.signaling.send({ t: 'failed' });
    this.options.emit({ type: 'connect-timeout' });
  }

  private clearConnectTimer(): void {
    if (this.connectTimer !== null) clearTimeout(this.connectTimer);
    this.connectTimer = null;
  }
}

function socketUrl(code: string): string {
  const scheme = location.protocol === 'https:' ? 'wss:' : 'ws:';
  return `${scheme}//${location.host}${ROUTES.viewerSocket(code)}`;
}
