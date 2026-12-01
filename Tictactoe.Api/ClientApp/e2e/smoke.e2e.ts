import { expect, test } from '@playwright/test';

// docs/acceptance-criteria/ClientSetup.md (CS-9, and CS-3 through the dev-server proxy)
test('CS-9 the app opens with the title "Tic-tac-toe"', async ({ page }) => {
  await page.goto('/');

  await expect(page).toHaveTitle('Tic-tac-toe');
});

test('CS-3 the dev server passes /api requests through to the real Api', async ({ request }) => {
  const response = await request.get('/api/bots');

  expect(response.status()).toBe(200);
  expect(await response.json()).toEqual([
    { difficulty: 'Normal', available: false },
    { difficulty: 'Hard', available: true },
  ]);
});
