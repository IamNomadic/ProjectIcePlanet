const { test, expect } = require('@playwright/test');

test('PermaFrost initializes in the existing website iframe', async ({ page }, testInfo) => {
  const errors = [];
  page.on('pageerror', error => errors.push(error.message));
  page.on('console', message => {
    if (message.type() === 'error') errors.push(message.text());
  });
  page.on('response', response => {
    if (new URL(response.url()).pathname.startsWith('/permafrost-web/') && !response.ok()) {
      errors.push(`Game resource HTTP ${response.status()}: ${response.url()}`);
    }
  });
  page.on('requestfailed', request => {
    if (new URL(request.url()).pathname.startsWith('/permafrost-web/')) {
      errors.push(`Game resource request failed: ${request.url()}`);
    }
  });

  // Observe Unity's initialization promise without changing the published loader.
  await page.route('**/permafrost-web/**/*.loader.js', async route => {
    const response = await route.fetch();
    const loader = await response.text();
    await route.fulfill({
      response,
      body: `${loader}
        const originalCreateUnityInstance = createUnityInstance;
        createUnityInstance = function (...args) {
          return originalCreateUnityInstance(...args).then(instance => {
            window.permafrostTestReady = true;
            return instance;
          }).catch(error => {
            window.permafrostTestError = String(error);
            throw error;
          });
        };
      `,
    });
  });

  await page.goto('/play-permafrost.html');
  const iframe = page.locator('iframe[src="permafrost-web/index.html"]');
  await expect(iframe).toBeVisible();
  const element = await iframe.elementHandle();
  const frame = element && await element.contentFrame();
  if (!frame) throw new Error('The PermaFrost iframe has no document.');
  await frame.waitForFunction(
    () => window.permafrostTestReady === true || window.permafrostTestError,
    undefined,
    { timeout: 180000 },
  );
  expect(await frame.evaluate(() => window.permafrostTestError), 'Unity initialization rejected').toBeUndefined();
  await expect(frame.locator('#unity-canvas')).toBeVisible();
  await page.waitForTimeout(3000);
  await testInfo.attach('permafrost-website', {
    body: await page.screenshot(),
    contentType: 'image/png',
  });
  expect(errors, 'Browser or Unity initialization errors').toEqual([]);
});
