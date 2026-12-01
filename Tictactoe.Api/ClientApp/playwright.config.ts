import { defineConfig, devices } from '@playwright/test';

// docs/acceptance-criteria/ClientSetup.md (CS-9): e2e tests run against the real backend.
// The Api is always started fresh with an empty Gemini key (a real environment variable beats .env),
// so e2e runs never call Gemini: Normal is unavailable and tests play Hard or Friend games only.
const apiUrl = 'http://localhost:5231';
const clientUrl = 'http://localhost:4200';

export default defineConfig({
  testDir: './e2e',
  testMatch: '**/*.e2e.ts',
  fullyParallel: true,
  forbidOnly: !!process.env['CI'],
  retries: process.env['CI'] ? 2 : 0,
  reporter: 'list',
  use: {
    baseURL: clientUrl,
    trace: 'on-first-retry',
  },
  projects: [{ name: 'chromium', use: { ...devices['Desktop Chrome'] } }],
  webServer: [
    {
      command: 'dotnet run --project .. --launch-profile http',
      url: `${apiUrl}/api/bots`,
      env: { Gemini__ApiKey: '' },
      reuseExistingServer: false,
      timeout: 120_000,
    },
    {
      command: 'npm start',
      url: clientUrl,
      reuseExistingServer: !process.env['CI'],
      timeout: 120_000,
    },
  ],
});
