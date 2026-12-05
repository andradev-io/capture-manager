import { ID_PATTERN, type ErrorCode, type ViewState, type WorkerToViewer } from '../protocol';

const SIMPLE_MESSAGES = ['waiting', 'allowed', 'denied', 'removed', 'failed', 'pong'] as const;
const ERROR_CODES: readonly string[] = [
  'bad-request', 'forbidden', 'unauthorized', 'not-found', 'ended', 'expired', 'too-large', 'unsupported-media',
  'rate-limited', 'waiting-full', 'share-full', 'bad-message', 'not-allowed', 'unknown-viewer', 'approval-timeout',
  'presenter-offline', 'invalid-link',
];

/** Validates one frame from the service. Anything not understood is `null`: never trust a field's type. */
export function parseServerMessage(data: unknown): WorkerToViewer | null {
  const fields = parseObject(data);
  if (!fields) return null;
  const { t } = fields;
  if (SIMPLE_MESSAGES.some((simple) => simple === t)) return { t } as WorkerToViewer;
  switch (t) {
    case 'hello':
      return typeof fields.viewerId === 'string' && ID_PATTERN.test(fields.viewerId) && fields.v === 1
        ? { t, v: 1, viewerId: fields.viewerId } : null;
    case 'offer':
      return typeof fields.sealed === 'string' ? { t, sealed: fields.sealed } : null;
    case 'ended':
      return fields.reason === 'ended' || fields.reason === 'expired' ? { t, reason: fields.reason } : null;
    case 'error':
      return typeof fields.code === 'string' && ERROR_CODES.includes(fields.code)
        ? { t, code: fields.code as ErrorCode } : null;
    default:
      return null;
  }
}

/** Validates the data channel message. Only `{show, paused}` is ever read. */
export function parseViewState(data: unknown): ViewState | null {
  const fields = parseObject(data);
  return fields && typeof fields.show === 'boolean' && typeof fields.paused === 'boolean'
    ? { show: fields.show, paused: fields.paused } : null;
}

function parseObject(data: unknown): Record<string, unknown> | null {
  if (typeof data !== 'string') return null;
  try {
    const value: unknown = JSON.parse(data);
    return typeof value === 'object' && value !== null && !Array.isArray(value) ? (value as Record<string, unknown>) : null;
  } catch {
    return null;
  }
}
