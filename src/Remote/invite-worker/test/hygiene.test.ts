import { env } from 'cloudflare:workers';
import { runInDurableObject } from 'cloudflare:test';
import { afterEach, describe, expect, it, vi } from 'vitest';
import wranglerConfig from '../wrangler.toml?raw';
import { SEALED, connectPresenter, connectViewer, createShare, joinedViewer } from './helpers';

const sources = import.meta.glob<string>('../src/**/*.ts', { query: '?raw', import: 'default', eager: true });
const handwritten = Object.entries(sources).filter(([path]) => !path.includes('/generated/'));

afterEach(() => vi.restoreAllMocks());

describe('nothing is logged', () => {
  it('writes nothing to the console during a full hand-shake', async () => {
    const spies = (['log', 'info', 'warn', 'error', 'debug'] as const).map((method) => vi.spyOn(console, method));
    const share = await createShare();
    const presenter = await connectPresenter(share);
    const { viewer, viewerId } = await joinedViewer(presenter, share.code);
    presenter.send({ t: 'decision', viewerId, allow: true });
    await viewer.expect('allowed');
    presenter.send({ t: 'offer', viewerId, sealed: SEALED });
    await viewer.expect('offer');
    viewer.send({ t: 'answer', sealed: SEALED });
    await presenter.expect('answer');
    viewer.sendRaw('garbage');
    await viewer.closed;
    presenter.send({ t: 'end' });
    await presenter.closed;

    for (const spy of spies) expect(spy).not.toHaveBeenCalled();
  });

  it('has no console call in the Worker or page sources', () => {
    expect(handwritten.length).toBeGreaterThan(10);
    for (const [path, text] of handwritten) expect(text, path).not.toMatch(/\bconsole\s*\./);
  });

  it('has observability turned off', () => {
    expect(wranglerConfig).toMatch(/\[observability\]\s*\nenabled = false/);
    expect(wranglerConfig).not.toMatch(/\[(logpush|tail_consumers|analytics_engine)/);
  });
});

describe('nothing is stored', () => {
  it('leaves the Durable Object storage empty through a whole share', async () => {
    const share = await createShare();
    const presenter = await connectPresenter(share);
    const { viewer, viewerId } = await joinedViewer(presenter, share.code);
    presenter.send({ t: 'decision', viewerId, allow: true });
    await viewer.expect('allowed');
    await connectViewer(share.code);

    const room = env.SHARE_ROOM.get(env.SHARE_ROOM.idFromName(share.code));
    const stored = await runInDurableObject(room, async (_room, state) => (await state.storage.list()).size);
    expect(stored).toBe(0);
  });

  it('uses no storage, KV, D1, R2 or alarm API in the Worker sources', () => {
    const forbidden = /\.storage\b|\bKVNamespace\b|\bD1Database\b|\bR2Bucket\b|\bsetAlarm\b|\bgetAlarm\b|\bacceptWebSocket\b|\bblockConcurrencyWhile\b/;
    for (const [path, text] of handwritten.filter(([file]) => !file.includes('/viewer/'))) expect(text, path).not.toMatch(forbidden);
    expect(wranglerConfig).not.toMatch(/kv_namespaces|d1_databases|r2_buckets/);
  });
});
