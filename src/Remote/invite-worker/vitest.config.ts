import { cloudflareTest } from '@cloudflare/vitest-pool-workers';
import { defineConfig } from 'vitest/config';

export default defineConfig({
  plugins: [
    cloudflareTest({
      wrangler: { configPath: './wrangler.toml' },
      miniflare: { bindings: { TIMEOUT_SCALE: '0.05' } },
    }),
  ],
  test: { include: ['test/**/*.test.ts'], testTimeout: 20_000 },
});
