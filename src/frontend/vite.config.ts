import { defineConfig } from 'vitest/config';
import react from '@vitejs/plugin-react';
import tailwindcss from '@tailwindcss/vite';
import { readFileSync, existsSync } from 'node:fs';
import { fileURLToPath } from 'node:url';

const certificate = fileURLToPath(new URL('../../.cache/devcert/localhost.pem', import.meta.url));
const privateKey = fileURLToPath(
  new URL('../../.cache/devcert/localhost-key.pem', import.meta.url),
);

export default defineConfig({
  plugins: [react(), tailwindcss()],
  server: {
    https: existsSync(certificate)
      ? { cert: readFileSync(certificate), key: readFileSync(privateKey) }
      : undefined,
    port: 5173,
    strictPort: true,
    proxy: {
      '/api': { target: 'http://127.0.0.1:5080', headers: { 'X-Forwarded-Proto': 'https' } },
      '/health': 'http://127.0.0.1:5080',
    },
  },
  test: {
    environment: 'jsdom',
    setupFiles: ['./src/test/setup.ts'],
    include: ['src/**/*.test.{ts,tsx}'],
    restoreMocks: true,
  },
});
