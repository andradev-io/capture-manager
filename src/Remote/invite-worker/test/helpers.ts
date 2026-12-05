import { SELF } from 'cloudflare:test';
import {
  ROUTES,
  type CreateShareResponse, type PresenterToWorker, type ViewerToWorker,
  type WorkerToPresenter, type WorkerToViewer,
} from '../src/protocol';

export const ORIGIN = 'http://example.com';
export const SEALED = 'A'.repeat(44);

export function request(path: string, init: RequestInit = {}): Promise<Response> {
  return SELF.fetch(new Request(`${ORIGIN}${path}`, init));
}

let nextAddress = 0;
export function freshAddress(): string {
  return `203.0.113.${(nextAddress++ % 250) + 1}-${crypto.randomUUID()}`;
}

export function postShare(body: unknown, headers: Record<string, string> = {}): Promise<Response> {
  return request(ROUTES.createShare, {
    method: 'POST',
    headers: { 'content-type': 'application/json', 'cf-connecting-ip': freshAddress(), ...headers },
    body: typeof body === 'string' ? body : JSON.stringify(body),
  });
}

export async function createShare(overrides: Record<string, unknown> = {}): Promise<CreateShareResponse> {
  const response = await postShare({ v: 1, maxViewers: 5, lifetimeSeconds: 600, ...overrides });
  if (response.status !== 201) throw new Error(`create share failed: ${response.status}`);
  return response.json();
}

/** A scripted WebSocket end: records frames, waits for the next one, remembers the close code. */
export class Script<Incoming extends { t: string }, Outgoing> {
  private readonly frames: Incoming[] = [];
  private waiting: ((frame: Incoming) => void) | null = null;
  readonly closed: Promise<number>;

  constructor(private readonly socket: WebSocket) {
    socket.accept();
    socket.addEventListener('message', (event) => {
      const frame = JSON.parse(event.data as string) as Incoming;
      if (this.waiting) {
        const resolve = this.waiting;
        this.waiting = null;
        resolve(frame);
      } else {
        this.frames.push(frame);
      }
    });
    this.closed = new Promise((resolve) => socket.addEventListener('close', (event) => resolve(event.code)));
  }

  send(message: Outgoing): void {
    this.socket.send(JSON.stringify(message));
  }

  sendRaw(data: string | ArrayBuffer): void {
    this.socket.send(data);
  }

  close(): void {
    this.socket.close(1000);
  }

  next(timeoutMs = 8000): Promise<Incoming> {
    const queued = this.frames.shift();
    if (queued) return Promise.resolve(queued);
    return new Promise((resolve, reject) => {
      const timer = setTimeout(() => {
        this.waiting = null;
        reject(new Error('timed out waiting for a frame'));
      }, timeoutMs);
      this.waiting = (frame) => { clearTimeout(timer); resolve(frame); };
    });
  }

  async expect<T extends Incoming['t']>(type: T): Promise<Extract<Incoming, { t: T }>> {
    const frame = await this.next();
    if (frame.t !== type) throw new Error(`expected ${type}, got ${JSON.stringify(frame)}`);
    return frame as Extract<Incoming, { t: T }>;
  }

  /** Resolves true when no frame arrives within `ms`. */
  async stayedQuiet(ms = 150): Promise<boolean> {
    if (this.frames.length > 0) return false;
    try {
      await this.next(ms);
      return false;
    } catch {
      return true;
    }
  }
}

export type PresenterScript = Script<WorkerToPresenter, PresenterToWorker>;
export type ViewerScript = Script<WorkerToViewer, ViewerToWorker>;

export async function openSocket(path: string, headers: Record<string, string>): Promise<WebSocket> {
  const response = await request(path, { headers: { upgrade: 'websocket', 'cf-connecting-ip': freshAddress(), ...headers } });
  if (response.status !== 101 || !response.webSocket) throw new Error(`upgrade refused: ${response.status}`);
  return response.webSocket;
}

export async function connectPresenter(share: { code: string; presenterToken: string }) {
  const socket = await openSocket(ROUTES.presenterSocket(share.code), { authorization: `Bearer ${share.presenterToken}` });
  const presenter: PresenterScript = new Script(socket);
  const ready = await presenter.expect('ready');
  return Object.assign(presenter, { ready });
}

export async function connectViewer(code: string, address = freshAddress()): Promise<{ viewer: ViewerScript; viewerId: string }> {
  const socket = await openSocket(ROUTES.viewerSocket(code), { origin: ORIGIN, 'cf-connecting-ip': address });
  const viewer: ViewerScript = new Script(socket);
  const hello = await viewer.expect('hello');
  return { viewer, viewerId: hello.viewerId };
}

/** A viewer that has joined and is waiting; the presenter has seen the join. */
export async function joinedViewer(presenter: PresenterScript, code: string, address?: string) {
  const { viewer, viewerId } = await connectViewer(code, address);
  viewer.send({ t: 'join', sealed: SEALED });
  await viewer.expect('waiting');
  await presenter.expect('join');
  return { viewer, viewerId };
}

export interface FrameSource {
  next(timeoutMs?: number): Promise<{ t: string }>;
}

/** Pings every second so the idle timeout (3.75 s when scaled) does not fire; returns the stop function. */
export function keepAlive(...scripts: { send(message: { t: 'ping' }): void }[]): () => void {
  const timer = setInterval(() => scripts.forEach((script) => script.send({ t: 'ping' })), 1000);
  return () => clearInterval(timer);
}

/** A viewer taken through join, allow, offer and answer: no phase timer runs on it any more. */
export async function seatedViewer(presenter: PresenterScript, code: string) {
  const joined = await joinedViewer(presenter, code);
  presenter.send({ t: 'decision', viewerId: joined.viewerId, allow: true });
  await joined.viewer.expect('allowed');
  presenter.send({ t: 'offer', viewerId: joined.viewerId, sealed: SEALED });
  await joined.viewer.expect('offer');
  joined.viewer.send({ t: 'answer', sealed: SEALED });
  await presenter.expect('answer');
  return joined;
}
