import { DEFAULT_STUN, STATE_CHANNEL, TIMEOUTS_MS, type ViewState } from '../../protocol';
import { parseViewState } from '../serverMessage';

export interface PeerEvents {
  onConnected(): void;
  onLost(): void;
  onViewState(state: ViewState): void;
}

/** A `disconnected` peer that does not recover within this time is treated as lost. */
const DISCONNECT_GRACE_MS = 5000;

type LatencyHint = RTCRtpReceiver & { jitterBufferTarget?: number | null };

/** Receive-only WebRTC peer: answers the presenter's offer and feeds the `<video>`. */
export class ViewerPeer {
  readonly connection = new RTCPeerConnection({ iceServers: [{ urls: DEFAULT_STUN }] });
  private disconnectTimer: ReturnType<typeof setTimeout> | null = null;

  constructor(video: HTMLVideoElement, events: PeerEvents) {
    this.connection.addEventListener('track', (event) => {
      video.srcObject = event.streams[0] ?? new MediaStream([event.track]);
      // A shared screen is read, not watched like a film: show the newest frame as soon as it can be shown.
      if ('jitterBufferTarget' in event.receiver) (event.receiver as LatencyHint).jitterBufferTarget = 0;
      void video.play().catch(() => undefined);
    });
    this.connection.addEventListener('datachannel', (event) => {
      if (event.channel.label !== STATE_CHANNEL) return;
      event.channel.addEventListener('message', (message) => {
        const state = parseViewState(message.data);
        if (state) events.onViewState(state);
      });
    });
    this.connection.addEventListener('connectionstatechange', () => this.followConnectionState(events));
  }

  // Only the peer connection decides whether the picture is gone: a still window sends no frames, so frames prove nothing.
  private followConnectionState(events: PeerEvents): void {
    const { connectionState } = this.connection;
    this.cancelDisconnectTimer();
    if (connectionState === 'connected') events.onConnected();
    else if (connectionState === 'failed' || connectionState === 'closed') events.onLost();
    else if (connectionState === 'disconnected') this.disconnectTimer = setTimeout(() => events.onLost(), DISCONNECT_GRACE_MS);
  }

  private cancelDisconnectTimer(): void {
    if (this.disconnectTimer !== null) clearTimeout(this.disconnectTimer);
    this.disconnectTimer = null;
  }

  /** Returns the full answer SDP, ICE candidates included (no trickle). */
  async answerOffer(offerSdp: string): Promise<string> {
    await this.connection.setRemoteDescription({ type: 'offer', sdp: offerSdp });
    await this.connection.setLocalDescription(await this.connection.createAnswer());
    await this.finishGathering();
    return this.connection.localDescription?.sdp ?? '';
  }

  close(): void {
    this.cancelDisconnectTimer();
    this.connection.close();
  }

  private finishGathering(): Promise<void> {
    return new Promise((resolve) => {
      const connection = this.connection;
      const done = () => {
        clearTimeout(giveUp);
        connection.removeEventListener('icegatheringstatechange', check);
        resolve();
      };
      const check = () => { if (connection.iceGatheringState === 'complete') done(); };
      const giveUp = setTimeout(done, TIMEOUTS_MS.ICE_GATHERING_PAGE);
      connection.addEventListener('icegatheringstatechange', check);
      check();
    });
  }
}
