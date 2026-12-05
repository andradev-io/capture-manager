/** One WebSocket end: sends JSON frames and closes at most once, never throwing on a dead socket. */
export class Peer<Outgoing> {
  private closed = false;

  constructor(private readonly socket: WebSocket) {}

  get isClosed(): boolean {
    return this.closed;
  }

  send(message: Outgoing): void {
    if (this.closed) return;
    try {
      this.socket.send(JSON.stringify(message));
    } catch {
      this.closed = true;
    }
  }

  close(code: number): void {
    if (this.closed) return;
    this.closed = true;
    try {
      this.socket.close(code);
    } catch {
      // Socket already gone: nothing left to close.
    }
  }

  onFrame(handler: (data: unknown) => void): void {
    this.socket.addEventListener('message', (event) => handler(event.data));
  }

  onGone(handler: () => void): void {
    this.socket.addEventListener('close', handler);
    this.socket.addEventListener('error', handler);
  }
}
