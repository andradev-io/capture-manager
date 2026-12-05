// Attacker checks against a RUNNING hand-shake Worker (wrangler dev): scripted presenter and viewer sockets, no app needed.
// Usage: node .claude/scripts/e2e-invite-live-attack.mjs [http://127.0.0.1:8787]
// Creates 2 shares (counts against the 20 creates / hour / address limit). Prints PASS / FAIL per check, exit code 1 on a failure.
// Covers: create with Origin; presenter socket with Origin / without token / wrong token / another share's token;
// viewer socket without or with a foreign Origin; forged offer for a waiting viewer (must never reach the viewer);
// offer / decision for unknown viewers; double decision; second answer; viewer of share A unknown to share B;
// presenter replacement and what the new presenter is (not) told; share-full join; sockets that never join (cap 20,
// 10 s join deadline);
// end -> every viewer `ended` + 4000, then `not-found`. Node 22+ (global WebSocket with headers, fetch).
const base = (process.argv[2] ?? 'http://127.0.0.1:8787').replace(/\/$/, '');
const wsBase = base.replace(/^http/, 'ws');
let failed = 0;
const check = (what, ok, detail = '') => { if (!ok) failed++; console.log(`${ok ? 'PASS' : 'FAIL'}  ${what}${detail ? '  (' + detail + ')' : ''}`); };
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
const fakeSealed = (n = 60) => 'A'.repeat(n); // right alphabet and size; the Worker never opens it

async function createShare(maxViewers = 1, headers = {}) {
  const r = await fetch(`${base}/api/shares`, { method: 'POST', headers: { 'content-type': 'application/json', ...headers }, body: JSON.stringify({ v: 1, maxViewers, lifetimeSeconds: 300 }) });
  return { status: r.status, body: await r.json().catch(() => null) };
}

/** Opens a socket and records every frame and the close code. Resolves on open or on an HTTP refusal. */
function open(url, headers) {
  const s = { frames: [], closeCode: null, opened: false, error: null };
  return new Promise((resolve) => {
    const ws = new WebSocket(url, { headers });
    s.ws = ws;
    ws.onopen = () => { s.opened = true; resolve(s); };
    ws.onmessage = (e) => s.frames.push(JSON.parse(e.data));
    ws.onclose = (e) => { s.closeCode = e.code; resolve(s); };
    ws.onerror = (e) => { s.error = e.message ?? 'error'; if (!s.opened) resolve(s); };
    setTimeout(() => resolve(s), 3000);
    s.send = (m) => ws.send(JSON.stringify(m));
    s.types = () => s.frames.map((f) => f.t + (f.t === 'error' ? ':' + f.code : '') + (f.t === 'ended' ? ':' + f.reason : ''));
  });
}
const presenter = (code, token, extra = {}) => open(`${wsBase}/api/shares/${code}/presenter`, { authorization: `Bearer ${token}`, ...extra });
const viewer = (code, origin = base) => open(`${wsBase}/s/${code}/ws`, origin ? { origin } : {});
async function joined(code) { const v = await viewer(code); await sleep(150); v.id = v.frames[0]?.viewerId; v.send({ t: 'join', sealed: fakeSealed() }); await sleep(250); return v; }

// --- HTTP: create ---
const browserCreate = await createShare(1, { origin: base });
check('create with an Origin header is refused (403)', browserCreate.status === 403, String(browserCreate.status));
const a = await createShare(1), b = await createShare(5);
check('create returns 201 with a 22-char code and a 43-char token', a.status === 201 && /^[\w-]{22}$/.test(a.body?.code) && /^[\w-]{43}$/.test(a.body?.presenterToken), String(a.status));
if (a.status !== 201 || b.status !== 201) { console.log('cannot continue: create refused (rate limit 20/h?)'); process.exit(1); }
check('two shares get different codes and tokens', a.body.code !== b.body.code && a.body.presenterToken !== b.body.presenterToken);

// --- presenter impersonation ---
const withOrigin = await presenter(a.body.code, a.body.presenterToken, { origin: base });
check('presenter socket with an Origin header is refused', !withOrigin.opened, `close ${withOrigin.closeCode}`);
const noToken = await open(`${wsBase}/api/shares/${a.body.code}/presenter`, {});
check('presenter socket without a token is refused', !noToken.opened);
const wrongToken = await presenter(a.body.code, 'B'.repeat(43));
check('presenter socket with a wrong token is refused', !wrongToken.opened);
const otherToken = await presenter(a.body.code, b.body.presenterToken);
check("presenter socket with another share's token is refused", !otherToken.opened);
const unknownShare = await presenter('C'.repeat(22), a.body.presenterToken);
check('presenter socket for an unknown code is refused', !unknownShare.opened);

const pa = await presenter(a.body.code, a.body.presenterToken);
await sleep(200);
check('real presenter gets ready', pa.opened && pa.types()[0] === 'ready', pa.types().join(','));
const pb = await presenter(b.body.code, b.body.presenterToken);
await sleep(200);

// --- viewer socket origin rule ---
const noOrigin = await viewer(a.body.code, null);
check('viewer socket without Origin is refused', !noOrigin.opened);
const foreign = await viewer(a.body.code, 'https://evil.example');
check('viewer socket with a foreign Origin is refused', !foreign.opened);

// --- rule 1: no offer before Allow ---
const v1 = await joined(a.body.code);
check('viewer gets hello then waiting', v1.types().join(',') === 'hello,waiting', v1.types().join(','));
check('presenter receives the join (sealed, opaque)', pa.frames.some((f) => f.t === 'join' && f.viewerId === v1.id));
pa.send({ t: 'offer', viewerId: v1.id, sealed: fakeSealed(200) });
await sleep(400);
check('forged offer for a WAITING viewer never reaches the viewer', !v1.frames.some((f) => f.t === 'offer'), v1.types().join(','));
check('presenter is told not-allowed', pa.types().includes('error:not-allowed'), pa.types().join(','));
pb.send({ t: 'offer', viewerId: v1.id, sealed: fakeSealed(200) });
pb.send({ t: 'decision', viewerId: v1.id, allow: true });
await sleep(400);
check("another share's presenter cannot reach this viewer (unknown-viewer)", !v1.frames.some((f) => f.t === 'offer' || f.t === 'allowed') && pb.types().filter((t) => t === 'error:unknown-viewer').length === 2, pb.types().join(','));

// --- presenter replaced: the new socket is not told about waiting viewers ---
const pa2 = await presenter(a.body.code, a.body.presenterToken);
await sleep(300);
check('older presenter socket gets ended:replaced and close 4000', pa.types().includes('ended:replaced') && pa.closeCode === 4000, `${pa.types().join(',')} close ${pa.closeCode}`);
check('new presenter socket gets ready only (no replay of the waiting viewer: app must keep its own list)', pa2.types().join(',') === 'ready', pa2.types().join(','));

// --- decisions, offers, answers out of order ---
pa2.send({ t: 'decision', viewerId: v1.id, allow: true });
await sleep(200);
pa2.send({ t: 'decision', viewerId: v1.id, allow: true });
await sleep(200);
check('allow reaches the viewer once; second decision is not-allowed', v1.types().filter((t) => t === 'allowed').length === 1 && pa2.types().includes('error:not-allowed'), `${v1.types().join(',')} | ${pa2.types().join(',')}`);
const full = await viewer(a.body.code);
await sleep(150);
full.send({ t: 'join', sealed: fakeSealed() });
await sleep(300);
check('join when maxViewers (1) is already allowed -> share-full + 4009, presenter not bothered', full.types().includes('error:share-full') && full.closeCode === 4009 && !pa2.frames.some((f) => f.t === 'join' && f.viewerId === full.frames[0]?.viewerId), `${full.types().join(',')} close ${full.closeCode}`);
pa2.send({ t: 'offer', viewerId: v1.id, sealed: fakeSealed(200) });
await sleep(200);
check('offer after allow reaches the viewer', v1.types().includes('offer'));
v1.send({ t: 'answer', sealed: fakeSealed(200) });
await sleep(200);
v1.send({ t: 'answer', sealed: fakeSealed(200) });
await sleep(300);
check('second answer -> bad-message + 4001', v1.types().includes('error:bad-message') && v1.closeCode === 4001, `${v1.types().join(',')} close ${v1.closeCode}`);
check('presenter got exactly one answer and then left:closed', pa2.frames.filter((f) => f.t === 'answer').length === 1 && pa2.types().includes('left'), pa2.types().join(','));

// --- sockets that never join: at most 20 per share, and each is closed 10 s after hello ---
const idle = [];
for (let i = 0; i < 21; i++) idle.push(await viewer(a.body.code));
await sleep(300);
const accepted = idle.slice(0, 20).filter((s) => s.opened && s.closeCode === null).length;
const extra = idle[20];
check('20 sockets that never join are accepted; the 21st gets waiting-full + 4009', accepted === 20 && extra.types().includes('error:waiting-full') && extra.closeCode === 4009, `${accepted} open, 21st: ${extra.types().join(',')} close ${extra.closeCode}`);
await sleep(10_500);
const timedOut = idle.slice(0, 20).filter((s) => s.closeCode === 4010).length;
check('a socket that never joins is closed with 4010 about 10 s after hello', timedOut === 20, `${timedOut} of 20 closed with 4010`);
const after = await viewer(a.body.code);
await sleep(200);
check('after the deadline a new socket is accepted again', after.opened && after.closeCode === null, after.types().join(','));
after.ws.close();
idle.forEach((s) => s.ws.close());

// --- end: viewers ended, code dead ---
const v2 = await viewer(b.body.code);
await sleep(200);
pb.send({ t: 'end' });
await sleep(400);
check('end -> viewer ended + 4000', v2.types().includes('ended:ended') && v2.closeCode === 4000, `${v2.types().join(',')} close ${v2.closeCode}`);
const late = await viewer(b.body.code);
await sleep(300);
check('after end the code answers not-found + 4004', late.types().includes('error:not-found') && late.closeCode === 4004, `${late.types().join(',')} close ${late.closeCode}`);
const reuse = await presenter(b.body.code, b.body.presenterToken);
check('after end the presenter token is dead', !reuse.opened || reuse.closeCode !== null);

pa2.send({ t: 'end' });
await sleep(300);
console.log(failed === 0 ? 'ATTACK CHECKS: PASS' : `ATTACK CHECKS: FAIL (${failed})`);
process.exit(failed === 0 ? 0 : 1);
