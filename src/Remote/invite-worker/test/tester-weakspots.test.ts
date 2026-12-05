import { describe, expect, it } from 'vitest';
import { LIMITS } from '../src/protocol';
import { SEALED, connectPresenter, connectViewer, createShare, freshAddress, joinedViewer } from './helpers';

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
  it('CURRENT (suggestion): viewer sockets that never join are not capped per share', async () => {
    const share = await createShare();
    await connectPresenter(share);
    const sockets = [];
    for (let count = 0; count < LIMITS.MAX_WAITING_PER_SHARE * 3; count++) sockets.push(await connectViewer(share.code));
    expect(sockets).toHaveLength(LIMITS.MAX_WAITING_PER_SHARE * 3);
  });

  it('CURRENT (suggestion): junk joins from 5 addresses use up the per-share join budget and lock out a real viewer for a minute', async () => {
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
