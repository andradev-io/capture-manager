import { spawn } from 'node:child_process';
import { mkdtemp, rm } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';

await import('./build-viewer.mjs');

// Miniflare writes Durable Object names (share codes) and traces to its persist folder. Keep that folder in the
// system temp directory and delete it when the dev server stops, so a throwaway share leaves nothing in the repository.
const throwaway = await mkdtemp(join(tmpdir(), 'invite-worker-dev-'));
const wrangler = fileURLToPath(new URL('../node_modules/wrangler/bin/wrangler.js', import.meta.url));
const server = spawn(process.execPath, [wrangler, 'dev', '--ip', '127.0.0.1', '--port', '8787', '--persist-to', throwaway], {
  stdio: 'inherit',
  env: { ...process.env, WRANGLER_LOG_PATH: join(throwaway, 'logs') },
});

let cleaned = false;
async function cleanUp() {
  if (cleaned) return;
  cleaned = true;
  server.kill();
  await rm(throwaway, { recursive: true, force: true, maxRetries: 5, retryDelay: 200 });
}

for (const signal of ['SIGINT', 'SIGTERM']) process.on(signal, () => cleanUp().then(() => process.exit(0)));
server.on('exit', (code) => cleanUp().then(() => process.exit(code ?? 0)));
