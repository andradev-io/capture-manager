import type { ErrorCode, ViewState, WorkerToViewer } from '../protocol';

export type ViewName =
  | 'invalid' | 'name' | 'waiting' | 'denied' | 'connecting' | 'picture' | 'paused' | 'idle'
  | 'ended' | 'removed' | 'failed' | 'full' | 'later';

export type ViewReason =
  | 'rate-limited' | 'presenter-offline' | 'approval-timeout' | 'connection-lost' | 'unexpected'
  | 'timeout' | 'dropped' | 'ended-or-lost';

export interface ViewerState {
  view: ViewName;
  reason?: ViewReason;
  peerUp: boolean;
  /** The picture has been on screen at least once: a later failure is a drop, not a failed start. */
  pictureShown: boolean;
  /** The hand-shake socket closed while the peer connection is still up. */
  serviceLost: boolean;
  /** When the presenter's app last said `show: false` (ms); null while it shows or has not said so. */
  hiddenAt: number | null;
  shared: ViewState | null;
}

export type ViewerEvent =
  | { type: 'name-submitted' }
  | { type: 'server'; message: WorkerToViewer }
  | { type: 'socket-closed' }
  | { type: 'link-rejected' }
  | { type: 'peer-connected' }
  | { type: 'peer-lost' }
  | { type: 'connect-timeout' }
  | { type: 'try-again' }
  | { type: 'channel'; state: ViewState };

const TERMINAL_VIEWS: readonly ViewName[] = ['invalid', 'denied', 'ended', 'removed', 'failed', 'full', 'later'];

export function initialState(linkIsValid: boolean): ViewerState {
  return { view: linkIsValid ? 'name' : 'invalid', peerUp: false, pictureShown: false, serviceLost: false, hiddenAt: null, shared: null };
}

export function isTerminal(view: ViewName): boolean {
  return TERMINAL_VIEWS.includes(view);
}

/** After the peer connection ends with the socket already gone, a `show: false` this recently means the share ended. */
const SHARE_ENDING_WINDOW_MS = 2000;

/** Pure apart from the `now` default: what the page shows after an event. Terminal views stay put. */
export function reduce(state: ViewerState, event: ViewerEvent, now = Date.now()): ViewerState {
  if (event.type === 'try-again') return canTryAgain(state) ? initialState(true) : state;
  if (isTerminal(state.view)) return state;
  switch (event.type) {
    case 'name-submitted': return { ...state, view: 'waiting' };
    case 'server': return reduceServerMessage(state, event.message);
    case 'socket-closed': return state.peerUp ? { ...state, serviceLost: true } : finish(state, 'later', 'connection-lost');
    case 'link-rejected': return finish(state, 'invalid');
    case 'peer-connected': return showSharedState({ ...state, peerUp: true });
    case 'peer-lost': return state.serviceLost ? finishAfterServiceLost(state, now) : finishFailed(state);
    case 'connect-timeout': return finish(state, 'failed', 'timeout');
    case 'channel': return showSharedState({ ...state, shared: event.state, hiddenAt: event.state.show ? null : now });
  }
}

function reduceServerMessage(state: ViewerState, message: WorkerToViewer): ViewerState {
  switch (message.t) {
    case 'allowed': return { ...state, view: 'connecting' };
    case 'denied': return finish(state, 'denied');
    case 'removed': return finish(state, 'removed');
    case 'ended': return finish(state, 'ended');
    case 'failed': return finishFailed(state);
    case 'error': return reduceError(state, message.code);
    default: return state;
  }
}

const ERROR_OUTCOMES: Partial<Record<ErrorCode, [ViewName, ViewReason?]>> = {
  'not-found': ['ended'],
  'invalid-link': ['invalid'],
  'ended': ['ended'],
  'expired': ['ended'],
  'share-full': ['full'],
  'waiting-full': ['full'],
  'rate-limited': ['later', 'rate-limited'],
  'presenter-offline': ['later', 'presenter-offline'],
  'approval-timeout': ['later', 'approval-timeout'],
};

function reduceError(state: ViewerState, code: ErrorCode): ViewerState {
  const [view, reason] = ERROR_OUTCOMES[code] ?? ['later', 'unexpected'];
  return finish(state, view, reason);
}

/** A failure after the picture was shown is a dropped connection; before it, a connection that never came up. */
function finishFailed(state: ViewerState): ViewerState {
  return finish(state, 'failed', state.pictureShown ? 'dropped' : 'timeout');
}

/** The peer ended and the socket was already gone: the page cannot tell an ended share from a dropped network. */
function finishAfterServiceLost(state: ViewerState, now: number): ViewerState {
  const hidden = state.hiddenAt !== null && now - state.hiddenAt <= SHARE_ENDING_WINDOW_MS;
  return hidden ? finish(state, 'ended') : finish(state, 'failed', 'ended-or-lost');
}

export function canTryAgain(state: ViewerState): boolean {
  return state.view === 'failed' && (state.reason === 'dropped' || state.reason === 'ended-or-lost');
}

function finish(state: ViewerState, view: ViewName, reason?: ViewReason): ViewerState {
  const next: ViewerState = { ...state, view };
  if (reason) next.reason = reason;
  return next;
}

function showSharedState(state: ViewerState): ViewerState {
  if (!state.peerUp) return state;
  if (!state.shared) return { ...state, view: 'connecting' };
  if (state.shared.paused) return { ...state, view: 'paused' };
  if (!state.shared.show) return { ...state, view: 'idle' };
  return { ...state, view: 'picture', pictureShown: true };
}
