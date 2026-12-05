import { describe, expect, it } from 'vitest';
import type { WorkerToViewer } from '../src/protocol';
import { cleanName, readInviteLink } from '../src/viewer/link';
import { parseServerMessage, parseViewState } from '../src/viewer/serverMessage';
import { canTryAgain, initialState, reduce, type ViewerEvent, type ViewerState } from '../src/viewer/state';
import { textFor } from '../src/viewer/texts';

const server = (message: WorkerToViewer): ViewerEvent => ({ type: 'server', message });
const runAt = (now: number, state: ViewerState, ...events: ViewerEvent[]) => events.reduce((current, event) => reduce(current, event, now), state);
const run = (state: ViewerState, ...events: ViewerEvent[]) => runAt(0, state, ...events);
const joined = () => run(initialState(true), { type: 'name-submitted' });
const connecting = () => run(joined(), server({ t: 'allowed' }));
const watching = () => run(connecting(), { type: 'peer-connected' }, { type: 'channel', state: { show: true, paused: false } });

describe('viewer state reducer', () => {
  it('starts at the name form, or at "link not valid" for a bad link', () => {
    expect(initialState(true).view).toBe('name');
    expect(initialState(false).view).toBe('invalid');
  });

  it('walks name -> waiting -> connecting -> picture', () => {
    expect(joined().view).toBe('waiting');
    expect(connecting().view).toBe('connecting');
    expect(run(connecting(), { type: 'peer-connected' }).view).toBe('connecting');
    expect(watching().view).toBe('picture');
  });

  it('shows paused, nothing shared and picture from the data channel only', () => {
    const up = run(connecting(), { type: 'peer-connected' });
    expect(run(up, { type: 'channel', state: { show: false, paused: true } }).view).toBe('paused');
    expect(run(up, { type: 'channel', state: { show: true, paused: true } }).view).toBe('paused');
    expect(run(up, { type: 'channel', state: { show: false, paused: false } }).view).toBe('idle');
    expect(run(watching(), { type: 'channel', state: { show: false, paused: false } }).view).toBe('idle');
    expect(run(watching(), { type: 'channel', state: { show: false, paused: true } }, { type: 'channel', state: { show: true, paused: false } }).view).toBe('picture');
  });

  it('keeps a channel message received before the peer is up until it is', () => {
    const early = run(connecting(), { type: 'channel', state: { show: true, paused: false } });
    expect(early.view).toBe('connecting');
    expect(run(early, { type: 'peer-connected' }).view).toBe('picture');
  });

  it.each([
    [{ t: 'denied' }, 'denied'], [{ t: 'removed' }, 'removed'], [{ t: 'ended', reason: 'ended' }, 'ended'],
    [{ t: 'ended', reason: 'expired' }, 'ended'], [{ t: 'failed' }, 'failed'],
  ] as const)('maps %j to %s', (message, view) => {
    expect(run(joined(), server(message as WorkerToViewer)).view).toBe(view);
  });

  it.each([
    ['not-found', 'ended'], ['invalid-link', 'invalid'], ['share-full', 'full'], ['waiting-full', 'full'],
    ['rate-limited', 'later'], ['presenter-offline', 'later'], ['approval-timeout', 'later'], ['bad-message', 'later'],
    ['expired', 'ended'],
  ] as const)('maps the error %s to %s', (code, view) => {
    expect(run(joined(), server({ t: 'error', code })).view).toBe(view);
  });

  it('shows "could not connect" on the connect timeout, with the meeting-tool advice', () => {
    const state = run(connecting(), { type: 'connect-timeout' });
    expect(state.view).toBe('failed');
    expect(textFor(state.view, state.reason).body).toContain('share the app window in a meeting tool');
  });

  it('shows "link not valid" when the offer cannot be opened', () => {
    expect(run(connecting(), { type: 'link-rejected' }).view).toBe('invalid');
  });

  it('tells a lost connection after the picture from one that never came up', () => {
    expect(run(watching(), { type: 'peer-lost' })).toMatchObject({ view: 'failed', reason: 'dropped' });
    expect(run(connecting(), { type: 'peer-lost' })).toMatchObject({ view: 'failed', reason: 'timeout' });
  });

  it('treats a closed socket as lost service before the peer is up, and ignores it after', () => {
    expect(run(joined(), { type: 'socket-closed' })).toMatchObject({ view: 'later', reason: 'connection-lost' });
    expect(run(watching(), { type: 'socket-closed' }).view).toBe('picture');
  });

  it('keeps the picture but flags the lost service when the socket closes while watching', () => {
    const lost = run(watching(), { type: 'socket-closed' });
    expect(lost).toMatchObject({ view: 'picture', serviceLost: true, peerUp: true });
    expect(run(lost, { type: 'channel', state: { show: false, paused: true } }).view).toBe('paused');
  });

  it('keeps a still picture with a healthy peer indefinitely after the socket is lost', () => {
    const lost = runAt(1000, watching(), { type: 'socket-closed' });
    expect(lost).toMatchObject({ view: 'picture', serviceLost: true });
    // Nothing a still window can send (no frames, no events) changes the view: only the peer connection can end it.
    expect(runAt(10 * 60_000, lost, { type: 'channel', state: { show: true, paused: false } }).view).toBe('picture');
    expect(runAt(10 * 60_000, lost, { type: 'try-again' }).view).toBe('picture');
  });

  it('shows "Connection lost" with a retry when the peer ends after the socket was lost', () => {
    const lost = run(watching(), { type: 'socket-closed' });
    const ended = run(lost, { type: 'peer-lost' });
    expect(ended).toMatchObject({ view: 'failed', reason: 'ended-or-lost' });
    expect(textFor(ended.view, ended.reason).body).toBe('This share has ended or the connection was lost.');
    expect(canTryAgain(ended)).toBe(true);
    expect(run(ended, { type: 'try-again' })).toEqual(initialState(true));
  });

  it('treats show:false followed by the peer closing within 2 s, with the socket lost, as the share ending', () => {
    const lost = runAt(0, watching(), { type: 'socket-closed' });
    const hidden = runAt(10_000, lost, { type: 'channel', state: { show: false, paused: false } });
    expect(runAt(11_900, hidden, { type: 'peer-lost' }).view).toBe('ended');
    expect(runAt(12_100, hidden, { type: 'peer-lost' })).toMatchObject({ view: 'failed', reason: 'ended-or-lost' });
    const shownAgain = runAt(10_500, hidden, { type: 'channel', state: { show: true, paused: false } });
    expect(runAt(11_000, shownAgain, { type: 'peer-lost' })).toMatchObject({ view: 'failed', reason: 'ended-or-lost' });
  });

  it('does not read show:false as an ending while the socket is alive', () => {
    const hidden = runAt(0, watching(), { type: 'channel', state: { show: false, paused: false } });
    expect(runAt(100, hidden, { type: 'peer-lost' })).toMatchObject({ view: 'failed', reason: 'dropped' });
  });

  it('shows "This share has ended." when a retry gets not-found or ended', () => {
    for (const code of ['not-found', 'ended', 'expired'] as const) {
      const state = run(joined(), server({ t: 'error', code }));
      expect(state.view).toBe('ended');
      expect(textFor(state.view, state.reason).title).toBe('This share has ended');
    }
    expect(run(joined(), { type: 'link-rejected' }).view).toBe('invalid');
    expect(run(joined(), server({ t: 'error', code: 'invalid-link' })).view).toBe('invalid');
  });

  it('tells a dropped connection (failed after the picture) from a connection that never came up', () => {
    expect(run(watching(), server({ t: 'failed' }))).toMatchObject({ view: 'failed', reason: 'dropped' });
    expect(run(connecting(), server({ t: 'failed' }))).toMatchObject({ view: 'failed', reason: 'timeout' });
    const idle = run(connecting(), { type: 'peer-connected' }, { type: 'channel', state: { show: false, paused: false } });
    expect(run(idle, server({ t: 'failed' }))).toMatchObject({ view: 'failed', reason: 'timeout' });
    expect(textFor('failed', 'dropped').body).toContain('Ask to join again');
    expect(textFor('failed', 'timeout').body).toContain('share the app window in a meeting tool');
  });

  it('keeps "removed" for removed only, never for a failure', () => {
    expect(run(watching(), server({ t: 'failed' })).view).not.toBe('removed');
    expect(run(watching(), server({ t: 'removed' })).view).toBe('removed');
  });

  it('goes back to the name form only from a dropped connection', () => {
    expect(run(run(watching(), server({ t: 'failed' })), { type: 'try-again' })).toEqual(initialState(true));
    expect(run(run(connecting(), server({ t: 'failed' })), { type: 'try-again' }).view).toBe('failed');
    expect(run(run(watching(), server({ t: 'removed' })), { type: 'try-again' }).view).toBe('removed');
    expect(run(watching(), { type: 'try-again' }).view).toBe('picture');
  });

  it('never leaves a terminal view', () => {
    const ended = run(watching(), server({ t: 'ended', reason: 'ended' }));
    const after = run(ended, { type: 'peer-connected' }, { type: 'channel', state: { show: true, paused: false } }, { type: 'socket-closed' }, server({ t: 'allowed' }));
    expect(after).toBe(ended);
  });

  it('ignores messages that do not change the view', () => {
    expect(run(joined(), server({ t: 'waiting' }), server({ t: 'pong' })).view).toBe('waiting');
  });

  it('has a distinct title for every view and reason', () => {
    const states = [
      initialState(false), initialState(true), joined(), connecting(), watching(),
      run(watching(), { type: 'channel', state: { show: false, paused: true } }),
      run(watching(), { type: 'channel', state: { show: false, paused: false } }),
      run(joined(), server({ t: 'denied' })), run(joined(), server({ t: 'removed' })), run(joined(), server({ t: 'ended', reason: 'ended' })),
      run(connecting(), { type: 'connect-timeout' }), run(joined(), server({ t: 'error', code: 'share-full' })),
      run(joined(), server({ t: 'error', code: 'rate-limited' })), run(joined(), server({ t: 'error', code: 'presenter-offline' })),
      run(joined(), server({ t: 'error', code: 'approval-timeout' })), run(watching(), { type: 'peer-lost' }),
    ];
    const titles = states.map((state) => textFor(state.view, state.reason).title);
    expect(new Set(titles).size).toBe(titles.length);
  });
});

describe('link and name', () => {
  const code = 'oKGio6SlpqeoqaqrrK2urw';
  const secret = 'AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8';

  it('reads the code from the path and the secret from the fragment', () => {
    expect(readInviteLink(`/s/${code}`, `#k=${secret}`)).toEqual({ code, secret });
    expect(readInviteLink(`/s/${code}/`, `k=${secret}`)).toEqual({ code, secret });
  });

  it.each([
    ['no fragment', `/s/${code}`, ''], ['empty fragment', `/s/${code}`, '#'], ['other key', `/s/${code}`, `#x=${secret}`],
    ['short secret', `/s/${code}`, `#k=${secret.slice(1)}`], ['bad characters', `/s/${code}`, `#k=${'!'.repeat(43)}`],
    ['bad code', '/s/short', `#k=${secret}`], ['wrong path', `/x/${code}`, `#k=${secret}`],
  ])('rejects %s', (_label, path, hash) => {
    expect(readInviteLink(path, hash)).toBeNull();
  });

  it('accepts names of 1 to 40 characters after stripping invisible characters, trimmed', () => {
    expect(cleanName('  Ana  ', 40)).toBe('Ana');
    expect(cleanName('a'.repeat(40), 40)).toHaveLength(40);
    expect(cleanName('a'.repeat(41), 40)).toBeNull();
    for (const bad of ['', '   ', '‮', '​', '​‮ ⁠﻿؜', '\u0000\t\n']) {
      expect(cleanName(bad, 40), JSON.stringify(bad)).toBeNull();
    }
    expect(cleanName('a\u0000b', 40)).toBe('ab');
    expect(cleanName('‮Ana​⁦x⁩', 40)).toBe('Anax');
    expect(cleanName('tab\there\nline', 40)).toBe('tabhereline');
    expect(cleanName('​' + 'a'.repeat(40), 40)).toHaveLength(40);
    expect(cleanName('Zoë \u{1F600}', 40)).toBe('Zoë \u{1F600}');
  });
});

describe('service and channel message validation', () => {
  it('accepts the documented messages', () => {
    const valid = [
      '{"t":"hello","v":1,"viewerId":"EBESExQVFhcYGRobHB0eHw"}', '{"t":"waiting"}', '{"t":"allowed"}', '{"t":"denied"}',
      '{"t":"offer","sealed":"abc"}', '{"t":"removed"}', '{"t":"failed"}', '{"t":"ended","reason":"expired"}',
      '{"t":"error","code":"rate-limited"}', '{"t":"pong"}',
    ];
    for (const frame of valid) expect(parseServerMessage(frame), frame).not.toBeNull();
  });

  it('rejects everything else', () => {
    const invalid = [
      5, null, '', 'x', '[]', '{}', '{"t":"hello"}', '{"t":"hello","v":2,"viewerId":"EBESExQVFhcYGRobHB0eHw"}',
      '{"t":"hello","v":1,"viewerId":"short"}', '{"t":"offer"}', '{"t":"ended","reason":"x"}',
      '{"t":"error","code":"nope"}', '{"t":"constructor"}', '{"t":"toString"}',
    ];
    for (const frame of invalid) expect(parseServerMessage(frame), String(frame)).toBeNull();
  });

  it('reads only show and paused from the data channel, as booleans', () => {
    expect(parseViewState('{"show":true,"paused":false}')).toEqual({ show: true, paused: false });
    expect(parseViewState('{"show":true,"paused":false,"title":"secret"}')).toEqual({ show: true, paused: false });
    for (const bad of ['{"show":1,"paused":false}', '{"show":true}', '[]', 'x', 3, null]) expect(parseViewState(bad), String(bad)).toBeNull();
  });
});
