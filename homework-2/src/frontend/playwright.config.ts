import { defineConfig, devices } from '@playwright/test';

export default defineConfig({
  testDir: '../../tests/e2e',
  fullyParallel: false,
  workers: 1,
  retries: 0,
  timeout: 30000,
  reporter: 'list',
  use: {
    baseURL: 'http://127.0.0.1:5178',
    trace: 'on-first-retry',
    viewport: { width: 1440, height: 900 },
  },
  projects: [
    {
      name: 'chromium',
      use: { ...devices['Desktop Chrome'], viewport: { width: 1440, height: 900 } },
    },
  ],
  webServer: [
    {
      command:
        '/usr/local/share/dotnet/dotnet run --project ../backend/SupportTickets.Api.csproj --no-restore --disable-build-servers --urls http://127.0.0.1:5055',
      url: 'http://127.0.0.1:5055/health',
      reuseExistingServer: false,
      timeout: 60000,
    },
    {
      command: 'VITE_API_PROXY_TARGET=http://127.0.0.1:5055 npm run dev -- --host 127.0.0.1 --port 5178',
      url: 'http://127.0.0.1:5178',
      reuseExistingServer: false,
      timeout: 30000,
    },
  ],
});
