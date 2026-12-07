import { defineConfig, devices } from '@playwright/test';
export default defineConfig({
  testDir: './e2e',
  fullyParallel: false,
  retries: 0,
  use: { baseURL: 'http://127.0.0.1:5173', trace: 'retain-on-failure' },
  projects: [{ name: 'chromium', use: { ...devices['Desktop Chrome'] } }],
  webServer: [
    {
      command: 'dotnet run --project ../backend/BebinEnterprise.API --no-launch-profile',
      url: 'http://127.0.0.1:5080/health/live',
      reuseExistingServer: !process.env.CI,
      env: { ASPNETCORE_URLS: 'http://127.0.0.1:5080', ASPNETCORE_ENVIRONMENT: 'Development' },
    },
    { command: 'npm run dev', url: 'http://127.0.0.1:5173', reuseExistingServer: !process.env.CI },
  ],
});
