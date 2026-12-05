import { DurableObject } from 'cloudflare:workers';
import { fromBase64Url } from '../base64url';
import { clientAddress, errorResponse } from '../http';
import { CLOSE, type ErrorCode, type ShareCode } from '../protocol';
import { Share } from './share';
import { parseTimeoutScale } from './timer';

/** What the Worker tells a fresh room. `tokenHash` is base64url(SHA-256(presenterToken)). */
export interface RoomInit {
  code: ShareCode;
  tokenHash: string;
  expiresAt: number;
  lifetimeMs: number;
  maxViewers: number;
}

const BEARER = /^Bearer ([A-Za-z0-9_-]{43})$/;

/** One Durable Object per share code. Holds a `Share` in memory; never touches the storage API. */
export class ShareRoom extends DurableObject<Cloudflare.Env> {
  private share: Share | null = null;

  override async fetch(request: Request): Promise<Response> {
    switch (new URL(request.url).pathname) {
      case '/init': return this.initialise(await request.json());
      case '/presenter': return this.acceptPresenter(request);
      case '/viewer': return this.acceptViewer(request);
      default: return errorResponse(404, 'not-found');
    }
  }

  private initialise(init: RoomInit): Response {
    if (this.share) return new Response(null, { status: 409 });
    this.share = new Share({
      code: init.code,
      tokenHash: fromBase64Url(init.tokenHash),
      expiresAt: init.expiresAt,
      lifetimeMs: init.lifetimeMs,
      maxViewers: init.maxViewers,
      timeoutScale: parseTimeoutScale(this.env.TIMEOUT_SCALE),
    }, () => { this.share = null; });
    return new Response(null, { status: 201 });
  }

  private async acceptPresenter(request: Request): Promise<Response> {
    const share = this.share;
    if (!share) return errorResponse(404, 'not-found');
    const token = BEARER.exec(request.headers.get('authorization') ?? '')?.[1];
    if (!token || !(await share.acceptsToken(token))) return errorResponse(401, 'unauthorized');

    const [client, server] = openSocketPair();
    if (this.share === share) share.attachPresenter(server);
    else refuseSocket(server, 'not-found', CLOSE.NOT_FOUND);
    return new Response(null, { status: 101, webSocket: client });
  }

  private async acceptViewer(request: Request): Promise<Response> {
    const [client, server] = openSocketPair();
    const share = this.share;
    const addressKey = share ? await share.addressKey(clientAddress(request)) : '';
    if (share && this.share === share) share.attachViewer(server, addressKey);
    else refuseSocket(server, 'not-found', CLOSE.NOT_FOUND);
    return new Response(null, { status: 101, webSocket: client });
  }
}

function openSocketPair(): [WebSocket, WebSocket] {
  const pair = new WebSocketPair();
  const server = pair[1];
  server.accept();
  return [pair[0], server];
}

function refuseSocket(socket: WebSocket, code: ErrorCode, closeCode: number): void {
  socket.send(JSON.stringify({ t: 'error', code }));
  socket.close(closeCode);
}
