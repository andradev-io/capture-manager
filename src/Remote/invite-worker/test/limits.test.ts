import { describe, expect, it } from 'vitest';
import { LIMITS } from '../src/protocol';
import { SEALED, connectPresenter, connectViewer, createShare, freshAddress, joinedViewer } from './helpers';

describe('join limits', () => {
  it('caps viewers waiting for a decision at 10, then waiting-full and 4009', async () => {
    const share = await createShare({ maxViewers: 10 });
    const presenter = await connectPresenter(share);
    for (let count = 0; count < LIMITS.MAX_WAITING_PER_SHARE; count++) await joinedViewer(presenter, share.code);

    const extra = await connectViewer(share.code);
    extra.viewer.send({ t: 'join', sealed: SEALED });
    expect(await extra.viewer.expect('error')).toEqual({ t: 'error', code: 'waiting-full' });
    expect(await extra.viewer.closed).toBe(4009);
  });

  it('allows 6 joins per address per minute, then rate-limited and 4008', async () => {
    const share = await createShare();
    const presenter = await connectPresenter(share);
    const address = freshAddress();
    for (let count = 0; count < LIMITS.JOIN_ATTEMPTS_PER_ADDRESS_PER_MINUTE; count++) {
      await joinedViewer(presenter, share.code, address);
    }

    const refused = await connectViewer(share.code, address);
    refused.viewer.send({ t: 'join', sealed: SEALED });
    expect(await refused.viewer.expect('error')).toEqual({ t: 'error', code: 'rate-limited' });
    expect(await refused.viewer.closed).toBe(4008);

    const other = await connectViewer(share.code);
    other.viewer.send({ t: 'join', sealed: SEALED });
    await other.viewer.expect('waiting');
  });

  it('allows 30 joins per share per minute from all addresses, then rate-limited', async () => {
    const share = await createShare({ maxViewers: 10 });
    const presenter = await connectPresenter(share);
    for (let count = 0; count < LIMITS.JOIN_ATTEMPTS_PER_SHARE_PER_MINUTE; count++) {
      const { viewer, viewerId } = await joinedViewer(presenter, share.code);
      presenter.send({ t: 'decision', viewerId, allow: false });
      await viewer.expect('denied');
    }

    const refused = await connectViewer(share.code);
    refused.viewer.send({ t: 'join', sealed: SEALED });
    expect((await refused.viewer.expect('error')).code).toBe('rate-limited');
    expect(await refused.viewer.closed).toBe(4008);
  });

  it('keeps the rate limits per share', async () => {
    const busy = await createShare();
    const quiet = await createShare();
    const presenter = await connectPresenter(quiet);
    const address = freshAddress();
    const busyPresenter = await connectPresenter(busy);
    for (let count = 0; count < LIMITS.JOIN_ATTEMPTS_PER_ADDRESS_PER_MINUTE; count++) await joinedViewer(busyPresenter, busy.code, address);
    await joinedViewer(presenter, quiet.code, address);
  });
});

describe('message size and shape', () => {
  it('refuses a frame over 64 KiB with too-large and 4001', async () => {
    const share = await createShare();
    await connectPresenter(share);
    const { viewer } = await connectViewer(share.code);
    viewer.sendRaw(JSON.stringify({ t: 'join', sealed: 'A'.repeat(LIMITS.MAX_WS_MESSAGE_BYTES) }));
    expect(await viewer.expect('error')).toEqual({ t: 'error', code: 'too-large' });
    expect(await viewer.closed).toBe(4001);
  });

  it('refuses a sealed join over 512 characters with too-large', async () => {
    const share = await createShare();
    await connectPresenter(share);
    const { viewer } = await connectViewer(share.code);
    viewer.send({ t: 'join', sealed: 'A'.repeat(LIMITS.MAX_JOIN_SEALED_CHARS + 1) });
    expect((await viewer.expect('error')).code).toBe('too-large');
    expect(await viewer.closed).toBe(4001);
  });

  it('accepts a sealed join of exactly 512 characters', async () => {
    const share = await createShare();
    const presenter = await connectPresenter(share);
    const { viewer } = await connectViewer(share.code);
    viewer.send({ t: 'join', sealed: 'A'.repeat(LIMITS.MAX_JOIN_SEALED_CHARS) });
    await viewer.expect('waiting');
    await presenter.expect('join');
  });

  it('refuses a sealed SDP over 48 KiB from either side, and accepts exactly 48 KiB', async () => {
    const share = await createShare();
    const presenter = await connectPresenter(share);
    const { viewer, viewerId } = await joinedViewer(presenter, share.code);
    presenter.send({ t: 'decision', viewerId, allow: true });
    await viewer.expect('allowed');

    presenter.send({ t: 'offer', viewerId, sealed: 'A'.repeat(LIMITS.MAX_SDP_SEALED_CHARS + 1) });
    expect((await presenter.expect('error')).code).toBe('too-large');
    await presenter.closed;

    const again = await connectPresenter(share);
    again.send({ t: 'offer', viewerId, sealed: 'A'.repeat(LIMITS.MAX_SDP_SEALED_CHARS) });
    expect((await viewer.expect('offer')).sealed).toHaveLength(LIMITS.MAX_SDP_SEALED_CHARS);

    viewer.send({ t: 'answer', sealed: 'A'.repeat(LIMITS.MAX_SDP_SEALED_CHARS + 1) });
    expect((await viewer.expect('error')).code).toBe('too-large');
  });

  it('refuses malformed frames from the viewer with bad-message and 4001', async () => {
    const frames = [
      'not json', '[]', '"join"', '{}', '{"t":1}', '{"t":"nope"}', '{"t":"join"}', '{"t":"join","sealed":5}',
      '{"t":"join","sealed":"has spaces and is long enough to pass the minimum length"}', '{"t":"join","sealed":"short"}',
      '{"t":"toString"}', '{"t":"__proto__"}',
    ];
    const share = await createShare();
    await connectPresenter(share);
    for (const frame of frames) {
      const { viewer } = await connectViewer(share.code);
      viewer.sendRaw(frame);
      expect(await viewer.expect('error'), frame).toEqual({ t: 'error', code: 'bad-message' });
      expect(await viewer.closed, frame).toBe(4001);
    }
  });

  it('refuses binary frames', async () => {
    const share = await createShare();
    await connectPresenter(share);
    const { viewer } = await connectViewer(share.code);
    viewer.sendRaw(new Uint8Array([1, 2, 3]).buffer);
    expect((await viewer.expect('error')).code).toBe('bad-message');
  });

  it('refuses malformed frames from the presenter with bad-message and 4001', async () => {
    const frames = [
      '{"t":"decision"}', '{"t":"decision","viewerId":"x","allow":true}',
      `{"t":"decision","viewerId":"${'A'.repeat(22)}","allow":"yes"}`,
      `{"t":"decision","viewerId":"${'A'.repeat(22)}","allow":true,"reason":"invalid-link"}`,
      `{"t":"decision","viewerId":"${'A'.repeat(22)}","allow":false,"reason":"other"}`,
      `{"t":"offer","viewerId":"${'A'.repeat(22)}"}`, '{"t":"remove","viewerId":3}', '{"t":"viewer"}', 'garbage',
    ];
    const share = await createShare();
    for (const frame of frames) {
      const presenter = await connectPresenter(share);
      presenter.sendRaw(frame);
      expect(await presenter.expect('error'), frame).toEqual({ t: 'error', code: 'bad-message' });
      expect(await presenter.closed, frame).toBe(4001);
    }
  });
});
