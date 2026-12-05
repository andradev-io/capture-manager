import { describe, expect, it } from 'vitest';
import { ORIGIN, SEALED, Script, connectPresenter, connectViewer, createShare, joinedViewer, keepAlive, openSocket, seatedViewer, type FrameSource } from './helpers';

// vitest.config.ts sets TIMEOUT_SCALE=0.05: 120 s approval = 6 s, 30 s grace = 1.5 s, 15 s offer = 0.75 s.

describe('timeouts', () => {
  it('times out approval: viewer approval-timeout and 4010, presenter left timeout', async () => {
    const share = await createShare();
    const presenter = await connectPresenter(share);
    const { viewer, viewerId } = await joinedViewer(presenter, share.code);
    const stop = keepAlive(presenter, viewer);

    try {
      expect(await nextOfType(viewer, 'error')).toEqual({ t: 'error', code: 'approval-timeout' });
      expect(await viewer.closed).toBe(4010);
      expect(await nextOfType(presenter, 'left')).toEqual({ t: 'left', viewerId, reason: 'timeout' });
    } finally {
      stop();
    }
  });

  it('times out a missing offer after Allow: viewer failed and 4010, presenter left timeout', async () => {
    const share = await createShare();
    const presenter = await connectPresenter(share);
    const { viewer, viewerId } = await joinedViewer(presenter, share.code);
    presenter.send({ t: 'decision', viewerId, allow: true });
    await viewer.expect('allowed');

    await viewer.expect('failed');
    expect(await viewer.closed).toBe(4010);
    expect(await presenter.expect('left')).toEqual({ t: 'left', viewerId, reason: 'timeout' });
  });

  it('times out a missing answer after the offer', async () => {
    const share = await createShare();
    const presenter = await connectPresenter(share);
    const { viewer, viewerId } = await joinedViewer(presenter, share.code);
    presenter.send({ t: 'decision', viewerId, allow: true });
    await viewer.expect('allowed');
    presenter.send({ t: 'offer', viewerId, sealed: SEALED });
    await viewer.expect('offer');

    await viewer.expect('failed');
    expect(await viewer.closed).toBe(4010);
    expect((await presenter.expect('left')).reason).toBe('timeout');
  });

  it('discards a share whose presenter never connects', async () => {
    const share = await createShare();
    await new Promise((resolve) => setTimeout(resolve, 1700));

    const socket = await openSocket(`/s/${share.code}/ws`, { origin: ORIGIN });
    const viewer = new Script<{ t: string }, never>(socket);
    expect(await viewer.expect('error')).toEqual({ t: 'error', code: 'not-found' });
    expect(await viewer.closed).toBe(4004);
  });

  it('answers joins presenter-offline during the grace, resumes when the presenter returns', async () => {
    const share = await createShare();
    const presenter = await connectPresenter(share);
    presenter.close();
    await presenter.closed;

    const refused = await connectViewer(share.code);
    refused.viewer.send({ t: 'join', sealed: SEALED });
    expect(await refused.viewer.expect('error')).toEqual({ t: 'error', code: 'presenter-offline' });
    await refused.viewer.closed;

    const back = await connectPresenter(share);
    await joinedViewer(back, share.code);
  });

  it('ends the share after the reconnect grace: viewers ended, code not found', async () => {
    const share = await createShare();
    const presenter = await connectPresenter(share);
    const { viewer } = await seatedViewer(presenter, share.code);
    presenter.close();

    expect(await viewer.expect('ended')).toEqual({ t: 'ended', reason: 'ended' });
    expect(await viewer.closed).toBe(4000);
    const socket = await openSocket(`/s/${share.code}/ws`, { origin: ORIGIN });
    const late = new Script<{ t: string }, never>(socket);
    expect((await late.expect('error'))).toEqual({ t: 'error', code: 'not-found' });
  });

  it('closes a silent viewer socket with 4010 after the idle time, telling the presenter', async () => {
    const share = await createShare();
    const presenter = await connectPresenter(share);
    const { viewer, viewerId } = await joinedViewer(presenter, share.code);
    const stop = keepAlive(presenter);
    try {
      expect(await viewer.closed).toBe(4010);
      const left = await nextOfType(presenter, 'left');
      expect(left).toEqual({ t: 'left', viewerId, reason: 'timeout' });
    } finally {
      stop();
    }
  });
});

async function nextOfType(script: FrameSource, type: string) {
  for (;;) {
    const frame = await script.next(6000);
    if (frame.t === type) return frame;
  }
}
