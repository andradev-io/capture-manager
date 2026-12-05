import type { ErrorCode, ViewState, WorkerToViewer } from '../protocol';

export type ViewName =
  | 'invalid' | 'name' | 'waiting' | 'denied' | 'connecting' | 'picture' | 'paused' | 'idle'
  | 'ended' | 'removed' | 'failed' | 'full' | 'later';

export type ViewReason =
  | 'rate-limited' | 'presenter-offline' | 'approval-timeout' | 'connection-lost' | 'unexpected'
  | 'timeout' | 'dropped';

export interface ViewerState {
  view: ViewName;
  reason?: ViewReason;
  peerUp: boolean;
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
  | { type: 'channel'; state: ViewState };

const TERMINAL_VIEWS: readonly ViewName[] = ['invalid', 'denied', 'ended', 'removed', 'failed', 'full', 'later'];

export function initialState(linkIsValid: boolean): ViewerState {
  return { view: linkIsValid ? 'name' : 'invalid', peerUp: false, shared: null };
}

export function isTerminal(view: ViewName): boolean {
  return TERMINAL_VIEWS.includes(view);
}

/** Pure: what the page shows after an event. Terminal views stay put, so late messages cannot undo them. */
export function reduce(state: ViewerState, event: ViewerEvent): ViewerState {
  if (isTerminal(state.view)) return state;
  switch (event.type) {
    case 'name-submitted': return { ...state, view: 'waiting' };
    case 'server': return reduceServerMessage(state, event.message);
    case 'socket-closed': return state.peerUp ? state : finish(state, 'later', 'connection-lost');
    case 'link-rejected': return finish(state, 'invalid');
    case 'peer-connected': return showSharedState({ ...state, peerUp: true });
    case 'peer-lost': return state.peerUp ? finish(state, 'failed', 'dropped') : finish(state, 'failed', 'timeout');
    case 'connect-timeout': return finish(state, 'failed', 'timeout');
    case 'channel': return showSharedState({ ...state, shared: event.state });
  }
}

function reduceServerMessage(state: ViewerState, message: WorkerToViewer): ViewerState {
  switch (message.t) {
    case 'allowed': return { ...state, view: 'connecting' };
    case 'denied': return finish(state, 'denied');
    case 'removed': return finish(state, 'removed');
    case 'ended': return finish(state, 'ended');
    case 'failed': return finish(state, 'failed', 'timeout');
    case 'error': return reduceError(state, message.code);
    default: return state;
  }
}

const ERROR_OUTCOMES: Partial<Record<ErrorCode, [ViewName, ViewReason?]>> = {
  'not-found': ['invalid'],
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

function finish(state: ViewerState, view: ViewName, reason?: ViewReason): ViewerState {
  const next: ViewerState = { ...state, view };
  if (reason) next.reason = reason;
  return next;
}

function showSharedState(state: ViewerState): ViewerState {
  if (!state.peerUp) return state;
  if (!state.shared) return { ...state, view: 'connecting' };
  if (state.shared.paused) return { ...state, view: 'paused' };
  return { ...state, view: state.shared.show ? 'picture' : 'idle' };
}
