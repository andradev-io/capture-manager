import { expect, it } from 'vitest';
import { ORIGIN, Script, connectPresenter, createShare, keepAlive, openSocket, seatedViewer, type FrameSource } from './helpers';

// Lifetime is at least 300 s; with TIMEOUT_SCALE=0.05 that is 15 s. Kept alone in its file so it runs in parallel.
it('ends the share when its lifetime is reached, on both sides, and forgets it', async () => {
  const share = await createShare({ lifetimeSeconds: 300 });
  const presenter = await connectPresenter(share);
  const { viewer } = await seatedViewer(presenter, share.code);
  const stop = keepAlive(presenter, viewer);

  try {
    expect(await frameOfType(presenter, 'ended')).toEqual({ t: 'ended', reason: 'expired' });
    expect(await presenter.closed).toBe(4000);
    expect(await frameOfType(viewer, 'ended')).toEqual({ t: 'ended', reason: 'expired' });
    expect(await viewer.closed).toBe(4000);
  } finally {
    stop();
  }

  const socket = await openSocket(`/s/${share.code}/ws`, { origin: ORIGIN });
  const late = new Script<{ t: string }, never>(socket);
  expect(await late.expect('error')).toEqual({ t: 'error', code: 'not-found' });
}, 30_000);

async function frameOfType(script: FrameSource, type: string) {
  for (;;) {
    const frame = await script.next(20_000);
    if (frame.t === type) return frame;
  }
}
