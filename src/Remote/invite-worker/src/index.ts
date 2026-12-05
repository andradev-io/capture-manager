import { handleCreateShare } from './createShare';
import { errorResponse, hasOrigin, isWebSocketUpgrade, withBaseHeaders } from './http';
import { ROUTES } from './protocol';
import { assetResponse, viewerPageResponse } from './viewerPage';

export { ShareRoom } from './room/shareRoom';

const VIEWER_PAGE = /^\/s\/([A-Za-z0-9_-]{22})$/;
const VIEWER_SOCKET = /^\/s\/([A-Za-z0-9_-]{22})\/ws$/;
const PRESENTER_SOCKET = /^\/api\/shares\/([A-Za-z0-9_-]{22})\/presenter$/;
const BEARER_SHAPE = /^Bearer [A-Za-z0-9_-]{43}$/;

export default {
  async fetch(request: Request, env: Cloudflare.Env): Promise<Response> {
    return withBaseHeaders(await route(request, env));
  },
} satisfies ExportedHandler<Cloudflare.Env>;

async function route(request: Request, env: Cloudflare.Env): Promise<Response> {
  const url = new URL(request.url);
  if (request.method === 'POST' && url.pathname === ROUTES.createShare) return handleCreateShare(request, env);
  if (request.method !== 'GET') return errorResponse(404, 'not-found');

  if (url.pathname === ROUTES.health) return new Response('ok');
  const asset = assetResponse(url.pathname);
  if (asset) return asset;
  if (VIEWER_PAGE.test(url.pathname)) return viewerPageResponse(url);
  const viewerSocket = VIEWER_SOCKET.exec(url.pathname);
  if (viewerSocket) return forwardViewerSocket(request, env, url, viewerSocket[1]!);
  const presenterSocket = PRESENTER_SOCKET.exec(url.pathname);
  if (presenterSocket) return forwardPresenterSocket(request, env, presenterSocket[1]!);
  return errorResponse(404, 'not-found');
}

function forwardViewerSocket(request: Request, env: Cloudflare.Env, url: URL, code: string): Promise<Response> | Response {
  if (!isWebSocketUpgrade(request)) return errorResponse(400, 'bad-request');
  if (request.headers.get('origin') !== url.origin) return errorResponse(403, 'forbidden');
  return forwardToRoom(request, env, code, 'viewer');
}

function forwardPresenterSocket(request: Request, env: Cloudflare.Env, code: string): Promise<Response> | Response {
  if (!isWebSocketUpgrade(request)) return errorResponse(400, 'bad-request');
  if (hasOrigin(request)) return errorResponse(403, 'forbidden');
  if (!BEARER_SHAPE.test(request.headers.get('authorization') ?? '')) return errorResponse(401, 'unauthorized');
  return forwardToRoom(request, env, code, 'presenter');
}

function forwardToRoom(request: Request, env: Cloudflare.Env, code: string, role: 'viewer' | 'presenter'): Promise<Response> {
  const room = env.SHARE_ROOM.get(env.SHARE_ROOM.idFromName(code));
  return room.fetch(new Request(`https://room/${role}`, request));
}
