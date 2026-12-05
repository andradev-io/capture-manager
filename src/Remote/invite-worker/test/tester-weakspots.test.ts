import { describe, expect, it } from 'vitest';
import { LIMITS } from '../src/protocol';
import { ORIGIN, SEALED, Script, connectPresenter, connectViewer, createShare, freshAddress, joinedViewer, openSocket } from './helpers';

// Tester's checks (2026-12-04) of the weak spots named for the Invite end-to-end test. Some tests pin CURRENT behaviour that
// the test report lists as a finding / suggestion; they say so in their name, so a deliberate change updates them.
// vitest.config.ts sets TIMEOUT_SCALE=0.05: 30 s grace = 1.5 s.

const sleep = (ms: number) => new Promise((resolve) => setTimeout(resolve, ms));

describe('rule 1 under presenter changes', () => {
  it('a replaced presenter socket still cannot push an offer to a waiting viewer', async () => {
    const share = await createShare();
    const first = await connectPresenter(share);
    const { viewer, viewerId } = await joinedViewer(first, share.code);

    const second = await connectPresenter(share);
    second.send({ t: 'offer', viewerId, sealed: SEALED });
    expect(await second.expect('error')).toEqual({ t: 'error', code: 'not-allowed', viewerId });
    expect(await viewer.stayedQuiet(300)).toBe(true);
  });

  it('the presenter cannot allow a viewer that only opened the socket and never joined', async () => {
    const share = await createShare();
    const presenter = await connectPresenter(share);
    const { viewer, viewerId } = await connectViewer(share.code);
    presenter.send({ t: 'decision', viewerId, allow: true });
    expect(await presenter.expect('error')).toEqual({ t: 'error', code: 'not-allowed', viewerId });
    presenter.send({ t: 'offer', viewerId, sealed: SEALED });
    expect(await presenter.expect('error')).toEqual({ t: 'error', code: 'not-allowed', viewerId });
    expect(await viewer.stayedQuiet(300)).toBe(true);
  });

  it("a viewer cannot announce 'connected' before it answered (bad-message, 4001)", async () => {
    const share = await createShare();
    const presenter = await connectPresenter(share);
    const { viewer, viewerId } = await joinedViewer(presenter, share.code);
    presenter.send({ t: 'decision', viewerId, allow: true });
    await viewer.expect('allowed');
    viewer.send({ t: 'connected' });
    expect(await viewer.expect('error')).toEqual({ t: 'error', code: 'bad-message' });
    expect(await viewer.closed).toBe(4001);
    expect(await presenter.expect('left')).toEqual({ t: 'left', viewerId, reason: 'closed' });
  });
});

describe('presenter reconnect within the grace', () => {
  it('CURRENT: the new presenter socket gets only ready (no replay); a viewer that waited across the gap can still be allowed', async () => {
    const share = await createShare();
    const first = await connectPresenter(share);
    const { viewer, viewerId } = await joinedViewer(first, share.code);
    first.close();
    await sleep(200);

    const second = await connectPresenter(share);
    expect(await second.stayedQuiet(300)).toBe(true);
    second.send({ t: 'decision', viewerId, allow: true });
    await viewer.expect('allowed');
  });

  it('CURRENT: a viewer that left during the gap is not reported to the new presenter (app keeps a stale Waiting row until it acts)', async () => {
    const share = await createShare();
    const first = await connectPresenter(share);
    const { viewer, viewerId } = await joinedViewer(first, share.code);
    first.close();
    await sleep(200);
    viewer.close();
    await sleep(200);

    const second = await connectPresenter(share);
    expect(await second.stayedQuiet(300)).toBe(true);
    second.send({ t: 'decision', viewerId, allow: true });
    expect(await second.expect('error')).toEqual({ t: 'error', code: 'unknown-viewer', viewerId });
  });
});

describe('caps that a code-only stranger can reach', () => {
  it('caps sockets that never join at 20 per share: the 21st gets waiting-full and 4009', async () => {
    const share = await createShare();
    await connectPresenter(share);
    const sockets = [];
    for (let count = 0; count < 20; count++) sockets.push(await connectViewer(share.code));

    const socket = await openSocket(`/s/${share.code}/ws`, { origin: ORIGIN });
    const refused = new Script<{ t: string }, never>(socket);
    expect(await refused.expect('error')).toEqual({ t: 'error', code: 'waiting-full' });
    expect(await refused.closed).toBe(4009);
  });

  it('frees an unjoined slot when that socket closes, and counts only unjoined sockets', async () => {
    const share = await createShare();
    const presenter = await connectPresenter(share);
    const sockets = [];
    for (let count = 0; count < 19; count++) sockets.push(await connectViewer(share.code));
    await joinedViewer(presenter, share.code);
    const last = await connectViewer(share.code);
    last.viewer.close();
    await last.viewer.closed;
    await sleep(100);
    await connectViewer(share.code);
  });

  it('closes a socket that never joins 10 s after hello (0.5 s scaled) with 4010', async () => {
    const share = await createShare();
    await connectPresenter(share);
    const { viewer } = await connectViewer(share.code);
    expect(await viewer.closed).toBe(4010);
  });

  it('does not spend the per-share join budget on joins refused by the per-address gate', async () => {
    const share = await createShare({ maxViewers: 10 });
    const presenter = await connectPresenter(share);
    const noisy = freshAddress();
    for (let attempt = 0; attempt < LIMITS.JOIN_ATTEMPTS_PER_ADDRESS_PER_MINUTE; attempt++) {
      const { viewer, viewerId } = await joinedViewer(presenter, share.code, noisy);
      presenter.send({ t: 'decision', viewerId, allow: false, reason: 'invalid-link' });
      await viewer.expect('error');
    }
    for (let attempt = 0; attempt < 40; attempt++) {
      const refused = await connectViewer(share.code, noisy);
      refused.viewer.send({ t: 'join', sealed: SEALED });
      expect((await refused.viewer.expect('error')).code).toBe('rate-limited');
    }
    const real = await connectViewer(share.code);
    real.viewer.send({ t: 'join', sealed: SEALED });
    await real.viewer.expect('waiting');
  });

  it('CURRENT (trade-off): junk joins from many addresses that reach the presenter still use the per-share budget', async () => {
    const share = await createShare({ maxViewers: 10 });
    const presenter = await connectPresenter(share);
    for (let address = 0; address < 5; address++) {
      const key = freshAddress();
      for (let attempt = 0; attempt < LIMITS.JOIN_ATTEMPTS_PER_ADDRESS_PER_MINUTE; attempt++) {
        const { viewer, viewerId } = await joinedViewer(presenter, share.code, key);
        // What the app does with a join sealed with the wrong secret.
        presenter.send({ t: 'decision', viewerId, allow: false, reason: 'invalid-link' });
        await viewer.expect('error');
      }
    }
    const real = await connectViewer(share.code);
    real.viewer.send({ t: 'join', sealed: SEALED });
    expect(await real.viewer.expect('error')).toEqual({ t: 'error', code: 'rate-limited' });
  });
});

describe('the app reports a dropped peer with failed{viewerId}', () => {
  it('forwards failed to a viewer in the connected state and frees the slot', async () => {
    const share = await createShare({ maxViewers: 1 });
    const presenter = await connectPresenter(share);
    const first = await joinedViewer(presenter, share.code);
    presenter.send({ t: 'decision', viewerId: first.viewerId, allow: true });
    await first.viewer.expect('allowed');
    presenter.send({ t: 'offer', viewerId: first.viewerId, sealed: SEALED });
    await first.viewer.expect('offer');
    first.viewer.send({ t: 'answer', sealed: SEALED });
    await presenter.expect('answer');
    first.viewer.send({ t: 'connected' });
    await presenter.expect('connected');

    presenter.send({ t: 'failed', viewerId: first.viewerId });
    expect(await first.viewer.expect('failed')).toEqual({ t: 'failed' });
    await first.viewer.closed;

    const second = await joinedViewer(presenter, share.code);
    presenter.send({ t: 'decision', viewerId: second.viewerId, allow: true });
    await second.viewer.expect('allowed');
  });
});
