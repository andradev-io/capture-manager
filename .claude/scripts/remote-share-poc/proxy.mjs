// Proof of concept: a gate in front of the app's web viewer, so the viewer can be put behind a tunnel
// (ngrok, cloudflared, zrok, ...) without the app itself being reachable. NOT a product feature: see
// .claude/docs/remote-share-poc.md.
//
//   node proxy.mjs --target <app port> [--port 8787] [--max-viewers 3] [--token <secret>]
//
// What it adds over a bare tunnel:
//   - a secret in the link (?k=...), exchanged for a cookie and removed from the address bar;
//   - a cap on simultaneous viewers;
//   - Host / Origin rewritten to loopback, which the app requires;
//   - a line per viewer and a traffic figure every 5 s.
// Node standard library only.
import { randomBytes, timingSafeEqual } from 'node:crypto';
import http from 'node:http';
import net from 'node:net';

const argument = (name, fallback) => {
  const index = process.argv.indexOf(name);
  return index >= 0 && index + 1 < process.argv.length ? process.argv[index + 1] : fallback;
};
const TARGET_PORT = Number(argument('--target', 47800));
const LISTEN_PORT = Number(argument('--port', 8787));
const MAX_VIEWERS = Number(argument('--max-viewers', 3));
const TOKEN = argument('--token', randomBytes(24).toString('base64url'));
const COOKIE = 'cm_share';
const TARGET_HOST = `127.0.0.1:${TARGET_PORT}`;
// Hop-by-hop or identifying headers that must not reach the app: it only trusts loopback callers.
const DROPPED = new Set(['host', 'origin', 'cookie', 'referer', 'forwarded', 'x-forwarded-for', 'x-forwarded-host', 'x-forwarded-proto', 'x-real-ip']);

let viewers = 0;
let bytesToViewers = 0;
const stamp = () => new Date().toISOString().slice(11, 23);
const log = (...parts) => console.log(stamp(), ...parts);

const sameSecret = (candidate) => {
  const given = Buffer.from(String(candidate ?? ''));
  const expected = Buffer.from(TOKEN);
  return given.length === expected.length && timingSafeEqual(given, expected);
};
const cookieOf = (request) => {
  const match = /(?:^|;\s*)cm_share=([^;]+)/.exec(request.headers.cookie ?? '');
  return match ? decodeURIComponent(match[1]) : null;
};
const isAllowed = (request) => sameSecret(cookieOf(request));
const caller = (request) => String(request.headers['x-forwarded-for'] ?? request.socket.remoteAddress ?? '?').split(',')[0].trim();
const forwardedHeaders = (request) => {
  const headers = { host: TARGET_HOST };
  for (const [name, value] of Object.entries(request.headers)) if (!DROPPED.has(name)) headers[name] = value;
  return headers;
};

function refuse(response, status, text) {
  response.writeHead(status, { 'content-type': 'text/plain; charset=utf-8', 'cache-control': 'no-store' });
  response.end(text);
}

const server = http.createServer((request, response) => {
  const url = new URL(request.url, 'http://gate');
  const key = url.searchParams.get('k');
  if (key !== null) {
    if (!sameSecret(key)) return refuse(response, 403, 'This link is not valid.');
    // Secret out of the address bar (history, screenshots, referrers): keep it in a cookie only this site reads.
    const secure = request.headers['x-forwarded-proto'] === 'https' ? '; Secure' : '';
    response.writeHead(302, {
      location: '/',
      'set-cookie': `${COOKIE}=${encodeURIComponent(TOKEN)}; HttpOnly; SameSite=Strict; Path=/${secure}`,
      'cache-control': 'no-store',
      'referrer-policy': 'no-referrer',
    });
    return response.end();
  }
  if (!isAllowed(request)) return refuse(response, 403, 'Ask the presenter for a share link.');

  const upstream = http.request({ host: '127.0.0.1', port: TARGET_PORT, method: request.method, path: url.pathname + url.search, headers: forwardedHeaders(request) }, (answer) => {
    response.writeHead(answer.statusCode ?? 502, { ...answer.headers, 'referrer-policy': 'no-referrer' });
    answer.pipe(response);
  });
  upstream.on('error', () => refuse(response, 502, 'Capture Manager is not running.'));
  request.pipe(upstream);
});

server.on('upgrade', (request, socket) => {
  const reject = (line) => socket.end(`HTTP/1.1 ${line}\r\nConnection: close\r\n\r\n`);
  if (!isAllowed(request)) return reject('403 Forbidden');
  if (viewers >= MAX_VIEWERS) {
    log('viewer refused: limit of', MAX_VIEWERS, 'reached', caller(request));
    return reject('503 Service Unavailable');
  }

  const upstream = net.connect(TARGET_PORT, '127.0.0.1', () => {
    const lines = [`${request.method} ${request.url.split('?')[0]} HTTP/1.1`];
    for (const [name, value] of Object.entries(forwardedHeaders(request))) lines.push(`${name}: ${value}`);
    upstream.write(lines.join('\r\n') + '\r\n\r\n');
    upstream.on('data', (chunk) => { bytesToViewers += chunk.length; });
    upstream.pipe(socket);
    socket.pipe(upstream);
  });
  viewers++;
  log('viewer connected', caller(request), `(${viewers} now)`);
  let closed = false;
  const close = () => {
    if (closed) return;
    closed = true;
    viewers--;
    log('viewer gone', `(${viewers} now)`);
    upstream.destroy();
    socket.destroy();
  };
  upstream.on('error', close).on('close', close);
  socket.on('error', close).on('close', close);
});

// Loopback only: the tunnel client runs on this machine. Nothing on the network can reach the gate directly.
server.listen(LISTEN_PORT, '127.0.0.1', () => {
  log(`gate on http://127.0.0.1:${LISTEN_PORT} -> app on ${TARGET_HOST}, at most ${MAX_VIEWERS} viewer(s)`);
  log(`share path (append to the tunnel address): /?k=${TOKEN}`);
});

setInterval(() => {
  if (viewers > 0) log(`${viewers} viewer(s), ${(bytesToViewers * 8 / 5 / 1e6).toFixed(1)} Mbps to viewers`);
  bytesToViewers = 0;
}, 5000);
