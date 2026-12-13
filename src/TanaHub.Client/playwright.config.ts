import { defineConfig, devices } from '@playwright/test';
import { tmpdir } from 'node:os';
import { join } from 'node:path';

const baseURL = process.env.TANAHUB_TEST_URL ?? 'http://127.0.0.1:1420';
const port = new URL(baseURL).port || '1420';
const webkit = process.env.TANAHUB_TEST_BROWSER === 'webkit';
// The app uses system fonts. WebKit can defer document.fonts.ready until a
// deliberately pending cover is released, after its loading screenshot.
if (webkit) process.env.PW_TEST_SCREENSHOT_NO_FONTS_READY = '1';

export default defineConfig({
  testDir: './tests',
  fullyParallel: true,
  forbidOnly: Boolean(process.env.CI),
  retries: process.env.CI ? 1 : 0,
  workers: 2,
  reporter: 'list',
  outputDir: join(tmpdir(), 'tanahub-client-test-results'),
  use: {
    baseURL,
    screenshot: 'only-on-failure',
    video: 'retain-on-failure',
    trace: 'retain-on-failure',
    launchOptions: !webkit && process.env.PLAYWRIGHT_CHROMIUM_EXECUTABLE_PATH
      ? { executablePath: process.env.PLAYWRIGHT_CHROMIUM_EXECUTABLE_PATH }
      : {},
  },
  projects: [{
    name: webkit ? 'webkit' : 'chromium',
    use: {
      ...devices[webkit ? 'Desktop Safari' : 'Desktop Chrome'],
      // Artwork tests have separate 1x and Retina cases. Start both browsers at 1x.
      deviceScaleFactor: 1, viewport: { width: 1440, height: 1000 },
    },
  }],
  webServer: {
    command: `npm run dev -- --host 127.0.0.1 --port ${port}`,
    url: baseURL,
    reuseExistingServer: !process.env.CI,
    env: { TANAHUB_DATA_DIRECTORY: join(tmpdir(), 'tanahub-client-test-profile') },
    timeout: 60_000,
  },
});
