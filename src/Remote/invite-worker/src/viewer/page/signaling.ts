import { TIMEOUTS_MS, type ViewerToWorker, type WorkerToViewer } from '../../protocol';
import { parseServerMessage } from '../serverMessage';

export interface SignalingHandlers {
  onMessage(message: WorkerToViewer): void;
  onClosed(): void;
}

/** The viewer socket to the hand-shake service. Kept open for the whole session. */
export class Signaling {
  private readonly socket: WebSocket;
  private readonly pingTimer: ReturnType<typeof setInterval>;

  constructor(url: string, handlers: SignalingHandlers) {
    this.socket = new WebSocket(url);
    this.socket.addEventListener('message', (event) => {
      const message = parseServerMessage(event.data);
      if (message) handlers.onMessage(message);
    });
    this.socket.addEventListener('close', () => {
      clearInterval(this.pingTimer);
      handlers.onClosed();
    });
    this.pingTimer = setInterval(() => this.send({ t: 'ping' }), TIMEOUTS_MS.PING_INTERVAL);
  }

  send(message: ViewerToWorker): void {
    if (this.socket.readyState === WebSocket.OPEN) this.socket.send(JSON.stringify(message));
  }

  close(): void {
    clearInterval(this.pingTimer);
    this.socket.close();
  }
}
