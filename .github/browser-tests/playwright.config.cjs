const { defineConfig } = require('@playwright/test');
const path = require('node:path');

const python = process.platform === 'win32' ? 'python' : 'python3';
const site = process.env.PERMAFROST_TEST_SITE || path.resolve(__dirname, '..', '..', 'website');

module.exports = defineConfig({
  testDir: '.',
  testMatch: 'website.spec.cjs',
  timeout: 240000,
  retries: 0,
  workers: 1,
  reporter: [['list'], ['html', { open: 'never' }]],
  use: {
    baseURL: 'http://127.0.0.1:8000',
    viewport: { width: 1280, height: 720 },
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
    launchOptions: {
      args: ['--use-angle=swiftshader', '--enable-unsafe-swiftshader'],
    },
  },
  webServer: {
    command: `${python} -m http.server 8000 --bind 127.0.0.1 --directory "${site}"`,
    url: 'http://127.0.0.1:8000/play-permafrost.html',
    reuseExistingServer: false,
    timeout: 30000,
  },
});
