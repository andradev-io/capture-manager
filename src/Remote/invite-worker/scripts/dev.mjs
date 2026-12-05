import { spawn } from 'node:child_process';
import { lstat, mkdtemp, readdir, rm } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';

await import('./build-viewer.mjs');

// Miniflare writes Durable Object names (share codes) and traces to its persist folder. Keep that folder in the
// system temp directory and delete it when the dev server stops, so a throwaway share leaves nothing in the repository.
const PREFIX = 'invite-worker-dev-';
await removeStaleFolders();
const throwaway = await mkdtemp(join(tmpdir(), PREFIX));
const wrangler = fileURLToPath(new URL('../node_modules/wrangler/bin/wrangler.js', import.meta.url));
const server = spawn(process.execPath, [wrangler, 'dev', '--ip', '127.0.0.1', '--port', '8787', '--persist-to', throwaway], {
  stdio: 'inherit',
  env: { ...process.env, WRANGLER_LOG_PATH: join(throwaway, 'logs') },
});

// A hard kill skips the cleanup below and leaves share codes behind: sweep what earlier runs left. Only real folders
// (never links) directly inside the temp directory whose name starts with this script's prefix.
async function removeStaleFolders() {
  for (const name of await readdir(tmpdir())) {
    if (!name.startsWith(PREFIX)) continue;
    const path = join(tmpdir(), name);
    if ((await lstat(path)).isDirectory()) await rm(path, { recursive: true, force: true, maxRetries: 5, retryDelay: 200 });
  }
}

let cleaned = false;
async function cleanUp() {
  if (cleaned) return;
  cleaned = true;
  server.kill();
  await rm(throwaway, { recursive: true, force: true, maxRetries: 5, retryDelay: 200 });
}

for (const signal of ['SIGINT', 'SIGTERM']) process.on(signal, () => cleanUp().then(() => process.exit(0)));
server.on('exit', (code) => cleanUp().then(() => process.exit(code ?? 0)));
