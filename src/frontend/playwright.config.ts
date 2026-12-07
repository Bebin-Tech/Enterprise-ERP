import { defineConfig, devices } from '@playwright/test';
export default defineConfig({
  testDir: './e2e',
  fullyParallel: false,
  retries: 0,
  globalTeardown: './e2e/teardown.ts',
  use: { baseURL: 'https://127.0.0.1:5173', ignoreHTTPSErrors: true, trace: 'retain-on-failure' },
  projects: [{ name: 'chromium', use: { ...devices['Desktop Chrome'] } }],
  webServer: [
    {
      command: 'pwsh -NoProfile -File ../../scripts/development/Start-E2EApi.ps1',
      url: 'http://127.0.0.1:5080/health/live',
      reuseExistingServer: false,
      timeout: 180000,
      stdout: 'pipe',
      env: { ASPNETCORE_URLS: 'http://127.0.0.1:5080', ASPNETCORE_ENVIRONMENT: 'Development' },
    },
    {
      command: 'npm run dev',
      url: 'https://127.0.0.1:5173',
      ignoreHTTPSErrors: true,
      reuseExistingServer: !process.env.CI,
    },
  ],
});
