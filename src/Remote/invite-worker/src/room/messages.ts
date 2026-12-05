import { ID_PATTERN, LIMITS, type PresenterToWorker, type ViewerToWorker } from '../protocol';

export type ParseFailure = 'bad-message' | 'too-large';
export type Parsed<T> = { ok: true; message: T } | { ok: false; code: ParseFailure };

// A sealed blob is opaque: only its alphabet and size are checked, never its content.
const SEALED_ALPHABET = /^[A-Za-z0-9_-]+$/;
const MIN_SEALED_CHARS = 38;

type Fields = Record<string, unknown>;
type Builder<T> = (fields: Fields) => Parsed<T>;

export function parsePresenterFrame(data: unknown): Parsed<PresenterToWorker> {
  return parseFrame(data, PRESENTER_BUILDERS);
}

export function parseViewerFrame(data: unknown): Parsed<ViewerToWorker> {
  return parseFrame(data, VIEWER_BUILDERS);
}

function parseFrame<T>(data: unknown, builders: Record<string, Builder<T>>): Parsed<T> {
  if (typeof data !== 'string') return failure('bad-message');
  if (new TextEncoder().encode(data).byteLength > LIMITS.MAX_WS_MESSAGE_BYTES) return failure('too-large');
  const fields = parseObject(data);
  if (!fields || typeof fields.t !== 'string') return failure('bad-message');
  const build = Object.hasOwn(builders, fields.t) ? builders[fields.t] : undefined;
  return build ? build(fields) : failure('bad-message');
}

function parseObject(text: string): Fields | null {
  try {
    const value: unknown = JSON.parse(text);
    return typeof value === 'object' && value !== null && !Array.isArray(value) ? (value as Fields) : null;
  } catch {
    return null;
  }
}

const PRESENTER_BUILDERS: Record<string, Builder<PresenterToWorker>> = {
  decision: (fields) => {
    const { viewerId, allow, reason } = fields;
    if (!isViewerId(viewerId) || typeof allow !== 'boolean') return failure('bad-message');
    if (reason === undefined) return success({ t: 'decision', viewerId, allow });
    if (allow || reason !== 'invalid-link') return failure('bad-message');
    return success({ t: 'decision', viewerId, allow, reason });
  },
  offer: (fields) => {
    const { viewerId } = fields;
    if (!isViewerId(viewerId)) return failure('bad-message');
    const sealed = readSealed(fields.sealed, LIMITS.MAX_SDP_SEALED_CHARS);
    return sealed.ok ? success({ t: 'offer', viewerId, sealed: sealed.message }) : sealed;
  },
  remove: (fields) => (isViewerId(fields.viewerId) ? success({ t: 'remove', viewerId: fields.viewerId }) : failure('bad-message')),
  failed: (fields) => (isViewerId(fields.viewerId) ? success({ t: 'failed', viewerId: fields.viewerId }) : failure('bad-message')),
  end: () => success({ t: 'end' }),
  ping: () => success({ t: 'ping' }),
};

const VIEWER_BUILDERS: Record<string, Builder<ViewerToWorker>> = {
  join: (fields) => {
    const sealed = readSealed(fields.sealed, LIMITS.MAX_JOIN_SEALED_CHARS);
    return sealed.ok ? success({ t: 'join', sealed: sealed.message }) : sealed;
  },
  answer: (fields) => {
    const sealed = readSealed(fields.sealed, LIMITS.MAX_SDP_SEALED_CHARS);
    return sealed.ok ? success({ t: 'answer', sealed: sealed.message }) : sealed;
  },
  connected: () => success({ t: 'connected' }),
  failed: () => success({ t: 'failed' }),
  ping: () => success({ t: 'ping' }),
};

function readSealed(value: unknown, maxChars: number): Parsed<string> {
  if (typeof value !== 'string') return failure('bad-message');
  if (value.length > maxChars) return failure('too-large');
  if (value.length < MIN_SEALED_CHARS || !SEALED_ALPHABET.test(value)) return failure('bad-message');
  return success(value);
}

function isViewerId(value: unknown): value is string {
  return typeof value === 'string' && ID_PATTERN.test(value);
}

function success<T>(message: T): Parsed<T> {
  return { ok: true, message };
}

function failure(code: ParseFailure): { ok: false; code: ParseFailure } {
  return { ok: false, code };
}
