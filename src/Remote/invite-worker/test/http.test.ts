import { env } from 'cloudflare:workers';
import { listDurableObjectIds } from 'cloudflare:test';
import { describe, expect, it } from 'vitest';
import { LIMITS, ROUTES } from '../src/protocol';
import { ORIGIN, connectPresenter, createShare, freshAddress, openSocket, postShare, request } from './helpers';

const BASE_HEADERS = { 'cache-control': 'no-store', 'referrer-policy': 'no-referrer', 'x-content-type-options': 'nosniff' };

function expectBaseHeaders(response: Response): void {
  for (const [name, value] of Object.entries(BASE_HEADERS)) expect(response.headers.get(name)).toBe(value);
}

describe('GET /healthz', () => {
  it('answers 200 ok with the base headers', async () => {
    const response = await request(ROUTES.health);
    expect(response.status).toBe(200);
    expect(await response.text()).toBe('ok');
    expectBaseHeaders(response);
  });

  it('answers 404 JSON for anything else', async () => {
    const response = await request('/nothing');
    expect(response.status).toBe(404);
    expect(await response.json()).toEqual({ error: 'not-found' });
    expectBaseHeaders(response);
  });
});

describe('POST /api/shares', () => {
  it('creates a share with a 128-bit code and a 256-bit token', async () => {
    const response = await postShare({ v: 1, maxViewers: 5, lifetimeSeconds: 600 });
    expect(response.status).toBe(201);
    expectBaseHeaders(response);
    const share = await response.json<Record<string, unknown>>();
    expect(share.code).toMatch(/^[A-Za-z0-9_-]{22}$/);
    expect(share.presenterToken).toMatch(/^[A-Za-z0-9_-]{43}$/);
    expect(share.maxViewers).toBe(5);
    expect(share.expiresAt as number).toBeGreaterThan(Date.now() + 590_000);
    expect(share.expiresAt as number).toBeLessThan(Date.now() + 610_000);
  });

  it('clamps viewers and lifetime into their ranges', async () => {
    const high = await createShare({ maxViewers: 99, lifetimeSeconds: 999_999 });
    expect(high.maxViewers).toBe(LIMITS.MAX_VIEWERS_MAX);
    expect(high.expiresAt).toBeLessThan(Date.now() + (LIMITS.LIFETIME_SECONDS_MAX + 5) * 1000);
    const low = await createShare({ maxViewers: 0, lifetimeSeconds: 1 });
    expect(low.maxViewers).toBe(LIMITS.MAX_VIEWERS_MIN);
    expect(low.expiresAt).toBeGreaterThan(Date.now() + (LIMITS.LIFETIME_SECONDS_MIN - 5) * 1000);
  });

  it('refuses a browser (Origin header) with 403', async () => {
    const response = await postShare({ v: 1, maxViewers: 5, lifetimeSeconds: 600 }, { origin: ORIGIN });
    expect(response.status).toBe(403);
    expect(await response.json()).toEqual({ error: 'forbidden' });
  });

  it('refuses a body that is not JSON with 415', async () => {
    const response = await postShare('{}', { 'content-type': 'text/plain' });
    expect(response.status).toBe(415);
    expect(await response.json()).toEqual({ error: 'unsupported-media' });
  });

  it('accepts a charset parameter on the media type', async () => {
    const response = await postShare({ v: 1, maxViewers: 1, lifetimeSeconds: 300 }, { 'content-type': 'application/json; charset=utf-8' });
    expect(response.status).toBe(201);
  });

  it('refuses a body over 1 KiB with 413', async () => {
    const response = await postShare(JSON.stringify({ v: 1, maxViewers: 5, lifetimeSeconds: 600, padding: 'x'.repeat(2000) }));
    expect(response.status).toBe(413);
    expect(await response.json()).toEqual({ error: 'too-large' });
  });

  it('refuses bad versions and bad fields with 400', async () => {
    const bodies = [
      'not json', '[]', 'null', '{"v":2,"maxViewers":5,"lifetimeSeconds":600}',
      '{"maxViewers":5,"lifetimeSeconds":600}', '{"v":1,"maxViewers":"5","lifetimeSeconds":600}',
      '{"v":1,"maxViewers":5}', '{"v":1,"maxViewers":null,"lifetimeSeconds":600}',
    ];
    for (const body of bodies) {
      const response = await postShare(body);
      expect(response.status, body).toBe(400);
      expect(await response.json()).toEqual({ error: 'bad-request' });
    }
  });

  it('allows 20 creations per hour per address, then 429', async () => {
    const address = freshAddress();
    const create = () => postShare({ v: 1, maxViewers: 5, lifetimeSeconds: 600 }, { 'cf-connecting-ip': address });
    for (let count = 0; count < LIMITS.CREATES_PER_ADDRESS_PER_HOUR; count++) expect((await create()).status).toBe(201);
    const refused = await create();
    expect(refused.status).toBe(429);
    expect(await refused.json()).toEqual({ error: 'rate-limited' });
    expect((await postShare({ v: 1, maxViewers: 5, lifetimeSeconds: 600 })).status).toBe(201);
  });
});

describe('GET /s/{code}', () => {
  const code = 'oKGio6SlpqeoqaqrrK2urw';

  it('serves the page with the specified headers and CSP', async () => {
    const response = await request(`/s/${code}`);
    expect(response.status).toBe(200);
    expectBaseHeaders(response);
    expect(response.headers.get('content-type')).toBe('text/html; charset=utf-8');
    expect(response.headers.get('x-robots-tag')).toBe('noindex');
    expect(response.headers.get('content-security-policy')).toBe(
      "default-src 'none'; script-src 'self'; style-src 'self'; connect-src 'self' ws://example.com; " +
      "media-src 'self' blob:; img-src 'self' data:; base-uri 'none'; form-action 'none'; frame-ancestors 'none'");
  });

  it('has no inline script or style, and a plain muted autoplaying video', async () => {
    const html = await (await request(`/s/${code}`)).text();
    expect(html).not.toMatch(/<script(?![^>]*\ssrc=)/i);
    expect(html).not.toMatch(/<style/i);
    expect(html).not.toMatch(/\sstyle=/i);
    expect(html).not.toMatch(/\son[a-z]+=/i);
    expect(html).toMatch(/<video[^>]*\bautoplay\b[^>]*\bmuted\b[^>]*\bplaysinline\b/);
  });

  it('serves its script and stylesheet from the same origin with the base headers', async () => {
    for (const [path, type] of [['/assets/viewer.js', 'text/javascript'], ['/assets/viewer.css', 'text/css']] as const) {
      const response = await request(path);
      expect(response.status).toBe(200);
      expect(response.headers.get('content-type')).toContain(type);
      expectBaseHeaders(response);
    }
  });

  it('does not touch the Durable Object, so link previews create nothing', async () => {
    const before = (await listDurableObjectIds(env.SHARE_ROOM)).length;
    await request(`/s/${code}`);
    await request(`/s/${code}`, { headers: { 'user-agent': 'WhatsApp/2.0' } });
    expect((await listDurableObjectIds(env.SHARE_ROOM)).length).toBe(before);
  });

  it('answers 404 for a malformed code', async () => {
    for (const path of ['/s/short', `/s/${code}x`, `/s/${'a'.repeat(21)}!`, '/s/', `/s/${code}/extra`]) {
      expect((await request(path)).status, path).toBe(404);
    }
  });
});

describe('viewer socket', () => {
  it('refuses a missing or foreign Origin with 403', async () => {
    const { code } = await createShare();
    for (const origin of [undefined, 'http://evil.example', 'https://example.com']) {
      const headers: Record<string, string> = { upgrade: 'websocket' };
      if (origin) headers.origin = origin;
      const response = await request(ROUTES.viewerSocket(code), { headers });
      expect(response.status, String(origin)).toBe(403);
    }
  });

  it('refuses a plain GET without upgrade with 400', async () => {
    const { code } = await createShare();
    expect((await request(ROUTES.viewerSocket(code), { headers: { origin: ORIGIN } })).status).toBe(400);
  });
});

describe('presenter socket', () => {
  it('accepts the right token', async () => {
    const share = await createShare();
    const presenter = await connectPresenter(share);
    presenter.close();
  });

  it('refuses a request with an Origin header, even with the right token', async () => {
    const share = await createShare();
    const response = await request(ROUTES.presenterSocket(share.code), {
      headers: { upgrade: 'websocket', origin: ORIGIN, authorization: `Bearer ${share.presenterToken}` },
    });
    expect(response.status).toBe(403);
  });

  it('refuses a missing, malformed, wrong or foreign token with 401', async () => {
    const share = await createShare();
    const other = await createShare();
    const attempts: Record<string, string>[] = [
      {},
      { authorization: 'Bearer' },
      { authorization: `Basic ${share.presenterToken}` },
      { authorization: `Bearer ${share.presenterToken.slice(1)}` },
      { authorization: `Bearer ${'A'.repeat(43)}` },
      { authorization: `Bearer ${other.presenterToken}` },
    ];
    for (const headers of attempts) {
      const response = await request(ROUTES.presenterSocket(share.code), { headers: { upgrade: 'websocket', ...headers } });
      expect(response.status, JSON.stringify(headers)).toBe(401);
      expect(await response.json()).toEqual({ error: 'unauthorized' });
    }
  });

  it('answers 404 for an unknown or malformed code', async () => {
    const token = 'A'.repeat(43);
    const unknown = await request(ROUTES.presenterSocket('A'.repeat(22)), { headers: { upgrade: 'websocket', authorization: `Bearer ${token}` } });
    expect(unknown.status).toBe(404);
    const malformed = await request('/api/shares/short/presenter', { headers: { upgrade: 'websocket', authorization: `Bearer ${token}` } });
    expect(malformed.status).toBe(404);
  });

  it('cannot reach the internal room routes from outside', async () => {
    expect((await request('/init', { method: 'POST', body: '{}' })).status).toBe(404);
    await expect(openSocket('/viewer', { origin: ORIGIN })).rejects.toThrow();
  });
});
