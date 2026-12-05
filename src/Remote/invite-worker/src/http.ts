import type { ErrorCode, HttpErrorBody } from './protocol';

const BASE_HEADERS: Record<string, string> = {
  'cache-control': 'no-store',
  'referrer-policy': 'no-referrer',
  'x-content-type-options': 'nosniff',
};

export function withBaseHeaders(response: Response): Response {
  if (response.status === 101) return response;
  const wrapped = new Response(response.body, response);
  for (const [name, value] of Object.entries(BASE_HEADERS)) wrapped.headers.set(name, value);
  return wrapped;
}

export function errorResponse(status: number, error: ErrorCode): Response {
  const body: HttpErrorBody = { error };
  return Response.json(body, { status });
}

export function hasOrigin(request: Request): boolean {
  return request.headers.has('origin');
}

export function isWebSocketUpgrade(request: Request): boolean {
  return request.headers.get('upgrade')?.toLowerCase() === 'websocket';
}

export function clientAddress(request: Request): string {
  return request.headers.get('cf-connecting-ip') ?? 'unknown';
}
