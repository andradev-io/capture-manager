// Viewer side of the live Invite e2e (e2e-invite-live.ps1): drives tabs of a headless Edge / Chrome through the DevTools
// protocol. Stateless CLI, one command per call. Node 22+ (global WebSocket and fetch), no packages.
//   node e2e-invite-live-cdp.mjs <port> open <url>              -> prints the new tab id (hooks installed before page scripts)
//   node e2e-invite-live-cdp.mjs <port> join <tab> <name>       -> types the name and presses "Ask to join"
//   node e2e-invite-live-cdp.mjs <port> status <tab>            -> JSON: view title, video size / time, peer states, frames seen
//   node e2e-invite-live-cdp.mjs <port> stats <tab>             -> JSON: inbound video (fps over 1 s, Mbps), candidate pair types
//   node e2e-invite-live-cdp.mjs <port> eval <tab> <expression> -> JSON result of an expression in the page
//   node e2e-invite-live-cdp.mjs <port> reload|back|close <tab>   (hooks are not re-installed after a reload)
//   node e2e-invite-live-cdp.mjs <port> resize <tab> <width> <height>
//   node e2e-invite-live-cdp.mjs <port> shot <tab> <file.png>
//   node e2e-invite-live-cdp.mjs <port> key <tab> Tab|Enter|<text>   (real keyboard input)
// Hooks (window.__ccm): every RTCPeerConnection, every data channel message, every WebSocket frame both ways, so a test can
// prove what reached the page (no offer before Allow; only {show,paused} on the channel).
const [port, command, tab, ...rest] = process.argv.slice(2);
const base = `http://127.0.0.1:${port}`;

const HOOK = `(() => {
  const ccm = window.__ccm = { pcs: [], channel: [], wsIn: [], wsOut: [], t0: performance.now() };
  const now = () => Math.round(performance.now() - ccm.t0);
  const NativePc = window.RTCPeerConnection;
  window.RTCPeerConnection = function (...args) {
    const pc = new NativePc(...args);
    ccm.pcs.push(pc);
    pc.addEventListener('datachannel', (e) => e.channel.addEventListener('message', (m) => ccm.channel.push({ at: now(), data: String(m.data) })));
    return pc;
  };
  window.RTCPeerConnection.prototype = NativePc.prototype;
  const NativeWs = window.WebSocket;
  window.WebSocket = function (...args) {
    const ws = new NativeWs(...args);
    ws.addEventListener('message', (e) => { let t = '?'; try { const m = JSON.parse(e.data); t = m.t + (m.code ? ':' + m.code : '') + (m.reason ? ':' + m.reason : ''); } catch {} ccm.wsIn.push({ at: now(), t, size: String(e.data).length }); });
    ws.addEventListener('close', (e) => ccm.wsIn.push({ at: now(), close: e.code }));
    const send = ws.send.bind(ws);
    ws.send = (d) => { let t = '?'; try { t = JSON.parse(d).t; } catch {} ccm.wsOut.push({ at: now(), t, size: String(d).length }); send(d); };
    return ws;
  };
  window.WebSocket.prototype = NativeWs.prototype;
  Object.assign(window.WebSocket, { OPEN: 1, CLOSED: 3, CONNECTING: 0, CLOSING: 2 });
})();`;

const STATUS = `(() => {
  const v = document.getElementById('video');
  const ccm = window.__ccm || { pcs: [], channel: [], wsIn: [], wsOut: [] };
  return {
    title: document.getElementById('view-title')?.textContent ?? null,
    body: document.getElementById('view-body')?.textContent ?? null,
    videoHidden: v ? v.hidden : null, videoWidth: v ? v.videoWidth : 0, videoHeight: v ? v.videoHeight : 0,
    currentTime: v ? Math.round(v.currentTime * 100) / 100 : 0,
    pcs: ccm.pcs.map((pc) => pc.connectionState + '/' + pc.iceConnectionState),
    channel: ccm.channel.slice(-5), wsIn: ccm.wsIn.map((m) => m.close ? 'close ' + m.close : m.t),
    wsOut: ccm.wsOut.map((m) => m.t),
    stats: document.getElementById('stats')?.textContent ?? '',
  };
})()`;

const STATS = `(async () => {
  const pc = window.__ccm.pcs.at(-1);
  if (!pc) return null;
  const sample = async () => { const r = await pc.getStats(); const out = {}; r.forEach((e) => { out[e.id] = e; }); return out; };
  const a = await sample(); await new Promise((r) => setTimeout(r, 2000)); const b = await sample();
  const inbound = (s) => Object.values(s).find((e) => e.type === 'inbound-rtp' && e.kind === 'video');
  const ia = inbound(a), ib = inbound(b);
  const pair = Object.values(b).find((e) => e.type === 'candidate-pair' && e.nominated && e.state === 'succeeded')
    ?? Object.values(b).find((e) => e.type === 'candidate-pair' && e.state === 'succeeded');
  const local = pair && b[pair.localCandidateId], remote = pair && b[pair.remoteCandidateId];
  const dt = ib && ia ? (ib.timestamp - ia.timestamp) / 1000 : 0;
  return {
    frameWidth: ib?.frameWidth, frameHeight: ib?.frameHeight,
    fps: dt ? Math.round((ib.framesDecoded - ia.framesDecoded) / dt * 10) / 10 : null,
    mbps: dt ? Math.round((ib.bytesReceived - ia.bytesReceived) * 8 / dt / 1e4) / 100 : null,
    framesDecoded: ib?.framesDecoded, keyFramesDecoded: ib?.keyFramesDecoded, packetsLost: ib?.packetsLost, pliCount: ib?.pliCount, firCount: ib?.firCount,
    decoder: ib?.decoderImplementation, codec: ib && b[ib.codecId]?.mimeType,
    localCandidate: local && local.candidateType + ' ' + local.protocol, remoteCandidate: remote && remote.candidateType + ' ' + remote.protocol,
    relayed: !!(local?.candidateType === 'relay' || remote?.candidateType === 'relay'),
  };
})()`;

async function cdp(wsUrl, run) {
  const ws = new WebSocket(wsUrl);
  await new Promise((resolve, reject) => { ws.onopen = resolve; ws.onerror = reject; });
  let id = 0;
  const pending = new Map();
  ws.onmessage = (e) => { const m = JSON.parse(e.data); if (m.id && pending.has(m.id)) { pending.get(m.id)(m); pending.delete(m.id); } };
  const send = (method, params = {}) => new Promise((resolve) => { const n = ++id; pending.set(n, resolve); ws.send(JSON.stringify({ id: n, method, params })); });
  try { return await run(send); } finally { ws.close(); }
}

async function target(id) {
  const list = await (await fetch(`${base}/json/list`)).json();
  const found = list.find((t) => t.id === id);
  if (!found) throw new Error('no such tab ' + id);
  return found.webSocketDebuggerUrl;
}

async function evaluate(id, expression) {
  return cdp(await target(id), async (send) => {
    const r = await send('Runtime.evaluate', { expression, awaitPromise: true, returnByValue: true });
    if (r.result?.exceptionDetails) return { error: r.result.exceptionDetails.exception?.description ?? r.result.exceptionDetails.text };
    return r.result?.result?.value;
  });
}

async function main() {
  switch (command) {
    case 'open': {
      const created = await (await fetch(`${base}/json/new?about:blank`, { method: 'PUT' })).json();
      await cdp(created.webSocketDebuggerUrl, async (send) => {
        await send('Page.enable');
        await send('Page.addScriptToEvaluateOnNewDocument', { source: HOOK });
        await send('Page.navigate', { url: tab });
        await new Promise((r) => setTimeout(r, 1500));
      });
      console.log(created.id);
      return;
    }
    case 'join': {
      const name = rest.join(' ');
      const result = await evaluate(tab, `(() => { const i = document.getElementById('name'); i.focus(); i.value = ${JSON.stringify(name)};
        i.dispatchEvent(new Event('input', { bubbles: true })); document.getElementById('submit').click();
        return { error: document.getElementById('name-error').textContent, title: document.getElementById('view-title').textContent, inputValue: i.value }; })()`);
      console.log(JSON.stringify(result));
      return;
    }
    case 'status': console.log(JSON.stringify(await evaluate(tab, STATUS))); return;
    case 'stats': console.log(JSON.stringify(await evaluate(tab, STATS))); return;
    case 'eval': console.log(JSON.stringify(await evaluate(tab, rest.join(' ')))); return;
    case 'reload': await cdp(await target(tab), (send) => send('Page.reload')); await new Promise((r) => setTimeout(r, 1500)); console.log('ok'); return;
    case 'back': await evaluate(tab, 'history.back()'); await new Promise((r) => setTimeout(r, 1500)); console.log('ok'); return;
    case 'close': await fetch(`${base}/json/close/${tab}`); console.log('ok'); return;
    case 'shot': {
      // Optional width (e.g. 360): emulated for this capture only; also prints whether the page scrolls sideways.
      const width = Number(rest[1] ?? 0);
      const [r, layout] = await cdp(await target(tab), async (send) => {
        if (width) { await send('Emulation.setDeviceMetricsOverride', { width, height: 740, deviceScaleFactor: 1, mobile: true }); await new Promise((s) => setTimeout(s, 600)); }
        const m = await send('Runtime.evaluate', { expression: '({ innerWidth, scrollWidth: document.documentElement.scrollWidth })', returnByValue: true });
        return [await send('Page.captureScreenshot', { format: 'png' }), m.result?.result?.value];
      });
      (await import('node:fs')).writeFileSync(rest[0], Buffer.from(r.result.data, 'base64'));
      console.log(JSON.stringify(layout));
      return;
    }
    case 'key': {
      const key = rest.join(' ');
      await cdp(await target(tab), async (send) => {
        const named = { Tab: 9, Enter: 13, Space: 32 };
        if (named[key] === undefined) return send('Input.insertText', { text: key });
        const params = { key, code: key, windowsVirtualKeyCode: named[key], text: key === 'Enter' ? '\r' : key === 'Space' ? ' ' : undefined };
        await send('Input.dispatchKeyEvent', { type: 'keyDown', ...params });
        return send('Input.dispatchKeyEvent', { type: 'keyUp', key, code: key, windowsVirtualKeyCode: named[key] });
      });
      console.log('ok');
      return;
    }
    case 'resize': { // node ... resize <tab> <width> <height>: window size, persists after this call (unlike Emulation)
      const browser = (await (await fetch(`${base}/json/version`)).json()).webSocketDebuggerUrl;
      const [width, height] = rest.map(Number);
      console.log(JSON.stringify(await cdp(browser, async (send) => {
        const { result } = await send('Browser.getWindowForTarget', { targetId: tab });
        return send('Browser.setWindowBounds', { windowId: result.windowId, bounds: { width, height } });
      })));
      return;
    }
    case 'cdp': { // raw: node ... cdp <tab> <method> <json params>
      const [method, params] = rest;
      console.log(JSON.stringify(await cdp(await target(tab), (send) => send(method, params ? JSON.parse(params) : {}))));
      return;
    }
    default: throw new Error('unknown command ' + command);
  }
}

main().catch((e) => { console.error('ERROR ' + (e?.message ?? e)); process.exit(1); });
