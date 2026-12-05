import { KeyedAttemptLimiter } from './attemptLimiter';
import { clientAddress, errorResponse, hasOrigin } from './http';
import {
  LIMITS, PROTOCOL_VERSION,
  type CreateShareRequest, type CreateShareResponse,
} from './protocol';
import { randomId, sha256 } from './secrets';
import { toBase64Url } from './base64url';
import type { RoomInit } from './room/shareRoom';

const HOUR_MS = 3_600_000;
const createLimiter = new KeyedAttemptLimiter(LIMITS.CREATES_PER_ADDRESS_PER_HOUR, HOUR_MS);

export async function handleCreateShare(request: Request, env: Cloudflare.Env): Promise<Response> {
  if (hasOrigin(request)) return errorResponse(403, 'forbidden');
  if (!createLimiter.record(clientAddress(request))) return errorResponse(429, 'rate-limited');
  if (!isJson(request)) return errorResponse(415, 'unsupported-media');

  const body = await readCappedText(request, LIMITS.CREATE_BODY_MAX_BYTES);
  if (body === null) return errorResponse(413, 'too-large');
  const parameters = parseCreateRequest(body);
  if (!parameters) return errorResponse(400, 'bad-request');

  return Response.json(await createShare(env, parameters), { status: 201 });
}

async function createShare(env: Cloudflare.Env, request: CreateShareRequest): Promise<CreateShareResponse> {
  const code = randomId(16);
  const presenterToken = randomId(32);
  const maxViewers = clamp(request.maxViewers, LIMITS.MAX_VIEWERS_MIN, LIMITS.MAX_VIEWERS_MAX);
  const lifetimeMs = clamp(request.lifetimeSeconds, LIMITS.LIFETIME_SECONDS_MIN, LIMITS.LIFETIME_SECONDS_MAX) * 1000;
  const expiresAt = Date.now() + lifetimeMs;

  const init: RoomInit = {
    tokenHash: toBase64Url(await sha256(presenterToken)),
    code, expiresAt, lifetimeMs, maxViewers,
  };
  const room = env.SHARE_ROOM.get(env.SHARE_ROOM.idFromName(code));
  const reply = await room.fetch('https://room/init', { method: 'POST', body: JSON.stringify(init) });
  if (reply.status !== 201) throw new Error('share room refused to initialise');
  return { code, presenterToken, expiresAt, maxViewers };
}

function isJson(request: Request): boolean {
  const mediaType = request.headers.get('content-type')?.split(';')[0]?.trim().toLowerCase();
  return mediaType === 'application/json';
}

function parseCreateRequest(text: string): CreateShareRequest | null {
  let value: unknown;
  try {
    value = JSON.parse(text);
  } catch {
    return null;
  }
  if (typeof value !== 'object' || value === null) return null;
  const { v, maxViewers, lifetimeSeconds } = value as Record<string, unknown>;
  if (v !== PROTOCOL_VERSION) return null;
  if (!isFiniteNumber(maxViewers) || !isFiniteNumber(lifetimeSeconds)) return null;
  return { v, maxViewers, lifetimeSeconds };
}

function isFiniteNumber(value: unknown): value is number {
  return typeof value === 'number' && Number.isFinite(value);
}

function clamp(value: number, min: number, max: number): number {
  return Math.min(max, Math.max(min, Math.trunc(value)));
}

/** Reads at most `maxBytes`; null when the body is larger, without buffering the rest. */
async function readCappedText(request: Request, maxBytes: number): Promise<string | null> {
  const declared = Number(request.headers.get('content-length'));
  if (declared > maxBytes) return null;
  if (!request.body) return '';
  const reader = request.body.getReader();
  const chunks: Uint8Array[] = [];
  let total = 0;
  for (;;) {
    const { done, value } = await reader.read();
    if (done) break;
    total += value.byteLength;
    if (total > maxBytes) {
      await reader.cancel();
      return null;
    }
    chunks.push(value);
  }
  return new TextDecoder().decode(concatenate(chunks, total));
}

function concatenate(chunks: Uint8Array[], total: number): Uint8Array {
  const joined = new Uint8Array(total);
  let offset = 0;
  for (const chunk of chunks) {
    joined.set(chunk, offset);
    offset += chunk.byteLength;
  }
  return joined;
}
