import { describe, expect, it } from 'vitest';
import { toBase64Url } from '../src/base64url';
import { openText, deriveSealKey, sealText } from '../src/viewer/seal';
import { ORIGIN, SEALED, Script, connectPresenter, connectViewer, createShare, joinedViewer, openSocket } from './helpers';

describe('full hand-shake with real sealing', () => {
  it('relays join, decision, offer, answer and connected between presenter and viewer', async () => {
    const share = await createShare();
    const secret = toBase64Url(crypto.getRandomValues(new Uint8Array(32)));
    const key = await deriveSealKey(secret, share.code);
    const presenter = await connectPresenter(share);
    const { viewer, viewerId } = await connectViewer(share.code);

    const sealedName = await sealText(key, { purpose: 'join', code: share.code, viewerId }, '{"name":"Ana"}');
    viewer.send({ t: 'join', sealed: sealedName });
    await viewer.expect('waiting');
    const join = await presenter.expect('join');
    expect(join).toEqual({ t: 'join', viewerId, sealed: sealedName });
    expect(await openText(key, { purpose: 'join', code: share.code, viewerId }, join.sealed)).toBe('{"name":"Ana"}');

    presenter.send({ t: 'decision', viewerId, allow: true });
    await viewer.expect('allowed');

    const sealedOffer = await sealText(key, { purpose: 'offer', code: share.code, viewerId }, '{"sdp":"v=0"}');
    presenter.send({ t: 'offer', viewerId, sealed: sealedOffer });
    const offer = await viewer.expect('offer');
    expect(await openText(key, { purpose: 'offer', code: share.code, viewerId }, offer.sealed)).toBe('{"sdp":"v=0"}');

    const sealedAnswer = await sealText(key, { purpose: 'answer', code: share.code, viewerId }, '{"sdp":"v=0"}');
    viewer.send({ t: 'answer', sealed: sealedAnswer });
    expect(await presenter.expect('answer')).toEqual({ t: 'answer', viewerId, sealed: sealedAnswer });

    viewer.send({ t: 'connected' });
    expect(await presenter.expect('connected')).toEqual({ t: 'connected', viewerId });

    presenter.send({ t: 'ping' });
    await presenter.expect('pong');
    viewer.send({ t: 'ping' });
    await viewer.expect('pong');
  });

  it('tells the presenter the share parameters on every connect', async () => {
    const share = await createShare({ maxViewers: 3 });
    const expected = { t: 'ready', code: share.code, expiresAt: share.expiresAt, maxViewers: 3 };
    const first = await connectPresenter(share);
    expect(first.ready).toEqual(expected);
    first.close();
    await first.closed;
    expect((await connectPresenter(share)).ready).toEqual(expected);
  });
});

describe('an offer is never forwarded to a viewer that is not allowed', () => {
  it('refuses an offer for a waiting viewer with not-allowed', async () => {
    const share = await createShare();
    const presenter = await connectPresenter(share);
    const { viewer, viewerId } = await joinedViewer(presenter, share.code);

    presenter.send({ t: 'offer', viewerId, sealed: SEALED });
    expect(await presenter.expect('error')).toEqual({ t: 'error', code: 'not-allowed', viewerId });
    expect(await viewer.stayedQuiet()).toBe(true);
  });

  it('refuses an offer for a viewer that has not joined, and for an unknown viewer', async () => {
    const share = await createShare();
    const presenter = await connectPresenter(share);
    const { viewer, viewerId } = await connectViewer(share.code);

    presenter.send({ t: 'offer', viewerId, sealed: SEALED });
    expect(await presenter.expect('error')).toEqual({ t: 'error', code: 'not-allowed', viewerId });
    presenter.send({ t: 'offer', viewerId: 'A'.repeat(22), sealed: SEALED });
    expect(await presenter.expect('error')).toEqual({ t: 'error', code: 'unknown-viewer', viewerId: 'A'.repeat(22) });
    expect(await viewer.stayedQuiet()).toBe(true);
  });

  it('refuses a second offer once the first was forwarded', async () => {
    const share = await createShare();
    const presenter = await connectPresenter(share);
    const { viewer, viewerId } = await joinedViewer(presenter, share.code);
    presenter.send({ t: 'decision', viewerId, allow: true });
    await viewer.expect('allowed');
    presenter.send({ t: 'offer', viewerId, sealed: SEALED });
    await viewer.expect('offer');

    presenter.send({ t: 'offer', viewerId, sealed: SEALED });
    expect((await presenter.expect('error')).code).toBe('not-allowed');
    expect(await viewer.stayedQuiet()).toBe(true);
  });

  it('refuses a decision for a viewer that is not waiting', async () => {
    const share = await createShare();
    const presenter = await connectPresenter(share);
    const { viewer, viewerId } = await joinedViewer(presenter, share.code);
    presenter.send({ t: 'decision', viewerId, allow: true });
    await viewer.expect('allowed');
    presenter.send({ t: 'decision', viewerId, allow: true });
    expect((await presenter.expect('error')).code).toBe('not-allowed');
  });
});

describe('message order is enforced', () => {
  it('treats a second join as bad-message and closes 4001', async () => {
    const share = await createShare();
    const presenter = await connectPresenter(share);
    const { viewer } = await joinedViewer(presenter, share.code);
    viewer.send({ t: 'join', sealed: SEALED });
    expect(await viewer.expect('error')).toEqual({ t: 'error', code: 'bad-message' });
    expect(await viewer.closed).toBe(4001);
    expect((await presenter.expect('left')).reason).toBe('closed');
  });

  it('treats a second answer as bad-message', async () => {
    const share = await createShare();
    const presenter = await connectPresenter(share);
    const { viewer, viewerId } = await joinedViewer(presenter, share.code);
    presenter.send({ t: 'decision', viewerId, allow: true });
    await viewer.expect('allowed');
    presenter.send({ t: 'offer', viewerId, sealed: SEALED });
    await viewer.expect('offer');
    viewer.send({ t: 'answer', sealed: SEALED });
    await presenter.expect('answer');

    viewer.send({ t: 'answer', sealed: SEALED });
    expect((await viewer.expect('error')).code).toBe('bad-message');
    expect(await viewer.closed).toBe(4001);
  });

  it('treats an answer before any offer, and connected before the answer, as bad-message', async () => {
    const share = await createShare();
    const presenter = await connectPresenter(share);
    const early = await joinedViewer(presenter, share.code);
    early.viewer.send({ t: 'answer', sealed: SEALED });
    expect((await early.viewer.expect('error')).code).toBe('bad-message');
    await presenter.expect('left');

    const premature = await joinedViewer(presenter, share.code);
    premature.viewer.send({ t: 'connected' });
    expect((await premature.viewer.expect('error')).code).toBe('bad-message');
  });
});

describe('presenter decisions', () => {
  it('denies a viewer with denied and 4003', async () => {
    const share = await createShare();
    const presenter = await connectPresenter(share);
    const { viewer, viewerId } = await joinedViewer(presenter, share.code);
    presenter.send({ t: 'decision', viewerId, allow: false });
    await viewer.expect('denied');
    expect(await viewer.closed).toBe(4003);
    expect(await presenter.stayedQuiet()).toBe(true);
  });

  it('answers an unreadable join with invalid-link and 4003, without bothering the presenter further', async () => {
    const share = await createShare();
    const presenter = await connectPresenter(share);
    const { viewer, viewerId } = await joinedViewer(presenter, share.code);
    presenter.send({ t: 'decision', viewerId, allow: false, reason: 'invalid-link' });
    expect(await viewer.expect('error')).toEqual({ t: 'error', code: 'invalid-link' });
    expect(await viewer.closed).toBe(4003);
  });

  it('removes an allowed viewer with removed and 4003, then forgets it', async () => {
    const share = await createShare();
    const presenter = await connectPresenter(share);
    const { viewer, viewerId } = await joinedViewer(presenter, share.code);
    presenter.send({ t: 'decision', viewerId, allow: true });
    await viewer.expect('allowed');
    presenter.send({ t: 'remove', viewerId });
    await viewer.expect('removed');
    expect(await viewer.closed).toBe(4003);

    presenter.send({ t: 'remove', viewerId });
    expect((await presenter.expect('error')).code).toBe('unknown-viewer');
  });

  it('tells the viewer when the app gives up connecting, and frees the slot', async () => {
    const share = await createShare({ maxViewers: 1 });
    const presenter = await connectPresenter(share);
    const first = await joinedViewer(presenter, share.code);
    presenter.send({ t: 'decision', viewerId: first.viewerId, allow: true });
    await first.viewer.expect('allowed');
    presenter.send({ t: 'failed', viewerId: first.viewerId });
    await first.viewer.expect('failed');

    const second = await joinedViewer(presenter, share.code);
    presenter.send({ t: 'decision', viewerId: second.viewerId, allow: true });
    await second.viewer.expect('allowed');
  });

  it('tells the presenter when the page reports failure, or the socket closes', async () => {
    const share = await createShare();
    const presenter = await connectPresenter(share);
    const gaveUp = await joinedViewer(presenter, share.code);
    presenter.send({ t: 'decision', viewerId: gaveUp.viewerId, allow: true });
    await gaveUp.viewer.expect('allowed');
    gaveUp.viewer.send({ t: 'failed' });
    expect(await presenter.expect('left')).toEqual({ t: 'left', viewerId: gaveUp.viewerId, reason: 'failed' });

    const gone = await joinedViewer(presenter, share.code);
    gone.viewer.close();
    expect(await presenter.expect('left')).toEqual({ t: 'left', viewerId: gone.viewerId, reason: 'closed' });
  });

  it('does not tell the presenter about a viewer that never joined', async () => {
    const share = await createShare();
    const presenter = await connectPresenter(share);
    const { viewer } = await connectViewer(share.code);
    viewer.close();
    expect(await presenter.stayedQuiet()).toBe(true);
  });
});

describe('share ending', () => {
  it('ends every viewer on `end`', async () => {
    const share = await createShare();
    const presenter = await connectPresenter(share);
    const waiting = await joinedViewer(presenter, share.code);
    const watching = await joinedViewer(presenter, share.code);
    presenter.send({ t: 'decision', viewerId: watching.viewerId, allow: true });
    await watching.viewer.expect('allowed');

    presenter.send({ t: 'end' });
    expect(await waiting.viewer.expect('ended')).toEqual({ t: 'ended', reason: 'ended' });
    expect(await watching.viewer.expect('ended')).toEqual({ t: 'ended', reason: 'ended' });
    expect(await waiting.viewer.closed).toBe(4000);
    expect(await watching.viewer.closed).toBe(4000);
    await presenter.closed;
  });

  it('answers a viewer socket for an ended code with not-found and 4004', async () => {
    const share = await createShare();
    const presenter = await connectPresenter(share);
    presenter.send({ t: 'end' });
    await presenter.closed;

    const socket = await openSocket(`/s/${share.code}/ws`, { origin: ORIGIN });
    const viewer = new Script<{ t: string; code?: string }, never>(socket);
    expect(await viewer.expect('error')).toEqual({ t: 'error', code: 'not-found' });
    expect(await viewer.closed).toBe(4004);
  });

  it('replaces an older presenter socket with ended/replaced and 4000', async () => {
    const share = await createShare();
    const older = await connectPresenter(share);
    const newer = await connectPresenter(share);
    expect(await older.expect('ended')).toEqual({ t: 'ended', reason: 'replaced' });
    expect(await older.closed).toBe(4000);
    newer.send({ t: 'ping' });
    await newer.expect('pong');
  });
});

describe('viewer cap', () => {
  it('refuses Allow past maxViewers with share-full, and tells later joiners the share is full', async () => {
    const share = await createShare({ maxViewers: 1 });
    const presenter = await connectPresenter(share);
    const first = await joinedViewer(presenter, share.code);
    const second = await joinedViewer(presenter, share.code);

    presenter.send({ t: 'decision', viewerId: first.viewerId, allow: true });
    await first.viewer.expect('allowed');
    presenter.send({ t: 'decision', viewerId: second.viewerId, allow: true });
    expect(await presenter.expect('error')).toEqual({ t: 'error', code: 'share-full', viewerId: second.viewerId });
    expect(await second.viewer.stayedQuiet()).toBe(true);

    const third = await connectViewer(share.code);
    third.viewer.send({ t: 'join', sealed: SEALED });
    expect(await third.viewer.expect('error')).toEqual({ t: 'error', code: 'share-full' });
    expect(await third.viewer.closed).toBe(4009);
  });
});
