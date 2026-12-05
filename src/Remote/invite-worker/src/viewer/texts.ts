import type { ViewName, ViewReason } from './state';

export interface ViewText {
  title: string;
  body: string;
}

const MEETING_TOOL_ADVICE = 'Ask the presenter to share the app window in a meeting tool instead.';

const VIEW_TEXTS: Record<ViewName, ViewText> = {
  invalid: { title: 'This link is not valid', body: 'It may have been copied wrongly, or the share has ended. Ask the presenter for a new link.' },
  name: { title: 'Ask to join', body: 'Type the name the presenter will see. They decide whether to let you in.' },
  waiting: { title: 'Waiting for approval', body: 'The presenter sees your name and decides. This can take a minute.' },
  denied: { title: 'Not allowed in', body: 'The presenter did not let you join.' },
  connecting: { title: 'Connecting', body: 'Setting up a direct connection to the presenter.' },
  picture: { title: 'Watching', body: 'You are watching the presenter\u2019s shared window.' },
  paused: { title: 'Sharing is paused', body: 'The picture returns when the presenter resumes.' },
  idle: { title: 'Nothing is shared right now', body: 'The presenter is not showing a window at the moment.' },
  ended: { title: 'This share has ended', body: 'Ask the presenter for a new link to watch again.' },
  removed: { title: 'You were removed', body: 'The presenter removed you from this share.' },
  failed: { title: 'Could not connect', body: `Your network may block direct connections. ${MEETING_TOOL_ADVICE}` },
  full: { title: 'This share is full', body: 'Too many people are watching or waiting. Try again in a few minutes.' },
  later: { title: 'Try again later', body: 'Reload the page to try again.' },
};

const REASON_TEXTS: Partial<Record<ViewReason, ViewText>> = {
  'rate-limited': { title: 'Too many attempts', body: 'Wait a minute, then reload the page.' },
  'presenter-offline': { title: 'The presenter is offline', body: 'Their app lost its connection. Try again in a moment.' },
  'approval-timeout': { title: 'No answer yet', body: 'The presenter did not answer in time. Reload the page to ask again.' },
  'connection-lost': { title: 'Connection to the service lost', body: 'Reload the page to try again.' },
  'ended-or-lost': { title: 'Connection lost', body: 'This share has ended or the connection was lost.' },
  'dropped': { title: 'Connection lost', body: 'The connection to the presenter dropped. Ask to join again.' },
};

export const SERVICE_LOST_NOTICE = 'Connection to the share service lost';
export const RETRY_LABEL = 'Ask to join again';

export function textFor(view: ViewName, reason?: ViewReason): ViewText {
  return (reason && REASON_TEXTS[reason]) || VIEW_TEXTS[view];
}
