// Proof of concept measurement: one viewer straight on the app and one through the share link, same process,
// same clock. Each video frame is matched by content, so "added delay" = arrival through the link minus arrival
// straight from the app.
//
//   node measure.mjs --local ws://127.0.0.1:<app port> --share "https://<tunnel>/?k=<secret>" [--seconds 20]
//
// Needs Node 22 (WebSocket with request headers).
import { createHash } from 'node:crypto';

const argument = (name, fallback) => {
  const index = process.argv.indexOf(name);
  return index >= 0 && index + 1 < process.argv.length ? process.argv[index + 1] : fallback;
};
const LOCAL = argument('--local');
const SHARE = new URL(argument('--share'));
const SECONDS = Number(argument('--seconds', 20));
const now = () => performance.now();
const digest = (data) => createHash('sha1').update(new Uint8Array(data)).digest('base64');
const percentile = (sorted, p) => (sorted.length ? sorted[Math.min(sorted.length - 1, Math.floor(sorted.length * p))] : NaN);

// The share link answers with a cookie; the socket then needs only the cookie, like a browser.
const answer = await fetch(SHARE, { redirect: 'manual', headers: { 'ngrok-skip-browser-warning': '1' } });
const cookie = (answer.headers.get('set-cookie') ?? '').split(';')[0];
if (answer.status !== 302 || !cookie) throw new Error(`share link refused: HTTP ${answer.status}`);
const remoteUrl = `${SHARE.protocol === 'https:' ? 'wss' : 'ws'}://${SHARE.host}/`;

function open(name, url, headers) {
  const viewer = { name, frames: new Map(), order: [], bytes: 0, texts: [], gaps: [], last: 0, opened: 0 };
  const started = now();
  const socket = new WebSocket(url, { headers });
  socket.binaryType = 'arraybuffer';
  socket.onopen = () => { viewer.opened = now() - started; };
  socket.onerror = (event) => console.log(name, 'socket error', event.message ?? '');
  socket.onclose = (event) => { viewer.closed = `${event.code} ${event.reason}`; };
  socket.onmessage = (event) => {
    const at = now();
    if (typeof event.data === 'string') return viewer.texts.push({ at, text: event.data });
    viewer.frames.set(digest(event.data), at);
    viewer.bytes += event.data.byteLength;
    if (viewer.last) viewer.gaps.push(at - viewer.last);
    viewer.last = at;
  };
  viewer.socket = socket;
  return viewer;
}

const local = open('local', LOCAL, {});
const remote = open('remote', remoteUrl, { cookie, 'ngrok-skip-browser-warning': '1' });
await new Promise((resolve) => setTimeout(resolve, SECONDS * 1000));
local.socket.close();
remote.socket.close();

const delays = [];
for (const [key, at] of remote.frames) if (local.frames.has(key)) delays.push(at - local.frames.get(key));
delays.sort((a, b) => a - b);
for (const viewer of [local, remote]) {
  const gaps = [...viewer.gaps].sort((a, b) => a - b);
  console.log(`${viewer.name.padEnd(6)} connect ${viewer.opened.toFixed(0)} ms, ${viewer.frames.size} frames (${(viewer.frames.size / SECONDS).toFixed(1)}/s), ` +
    `${(viewer.bytes * 8 / SECONDS / 1e6).toFixed(2)} Mbps, gap between frames p50 ${percentile(gaps, 0.5).toFixed(0)} / p95 ${percentile(gaps, 0.95).toFixed(0)} / max ${(gaps.at(-1) ?? NaN).toFixed(0)} ms` +
    (viewer.closed ? `, closed early: ${viewer.closed}` : ''));
}
console.log(`frames seen on both: ${delays.length}; added delay through the link p50 ${percentile(delays, 0.5).toFixed(0)} / p95 ${percentile(delays, 0.95).toFixed(0)} / max ${(delays.at(-1) ?? NaN).toFixed(0)} ms`);
const textDelays = remote.texts.map((entry, index) => (local.texts[index] ? entry.at - local.texts[index].at : NaN)).filter(Number.isFinite);
console.log(`text messages: local ${local.texts.length}, remote ${remote.texts.length}; added delay ${textDelays.map((value) => value.toFixed(0)).join(', ') || '-'} ms`);
process.exit(0);
