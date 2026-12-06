import AxeBuilder from '@axe-core/playwright';
import { expect, Page, test } from '@playwright/test';

// docs/acceptance-criteria/StartScreen.md: the start screen in a real browser, against the real backend.
// No Gemini key is set (see playwright.config.ts), so these tests play Friend and Hard games only.

const gameUrl = /\/game\/[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/;

/** A difficulty option: a button (NG-2). */
const level = (page: Page, name: 'Normal' | 'Hard') => page.getByRole('button', { name: new RegExp(`^${name}`) });
/** A mode card: a button (NG-1). */
const mode = (page: Page, name: 'Friend' | 'Bot') => page.getByRole('button', { name: new RegExp(`^${name}`) });
const startButton = (page: Page) => page.getByRole('button', { name: 'Start', exact: true });
const countdown = (page: Page) => page.getByRole('status');

async function gameIdFrom(page: Page): Promise<string> {
  const id = new URL(page.url()).pathname.split('/').pop();
  if (!id) throw new Error(`No game id in ${page.url()}`);
  return id;
}

test.describe('choices (SS-1 – SS-5)', () => {
  test('SS-1 nothing is chosen at first and Start is disabled', async ({ page }) => {
    await page.goto('/');

    await expect(page.getByRole('group', { name: 'Mode' })).toBeVisible();
    await expect(mode(page, 'Friend')).toHaveAttribute('aria-pressed', 'false');
    await expect(mode(page, 'Bot')).toHaveAttribute('aria-pressed', 'false');
    await expect(startButton(page)).toBeDisabled();
    await expect(page.getByRole('group', { name: 'Difficulty' })).toHaveCount(0);
  });

  test('SS-2 / SS-5 Bot reveals the difficulty and Start needs one', async ({ page }) => {
    await page.goto('/');

    await mode(page, 'Bot').click();
    await expect(page.getByRole('group', { name: 'Difficulty' })).toBeVisible();
    await expect(startButton(page)).toBeDisabled();

    await level(page, 'Hard').click();
    await expect(startButton(page)).toBeEnabled();

    await mode(page, 'Friend').click();
    await expect(page.getByRole('group', { name: 'Difficulty' })).toHaveCount(0);
    await expect(startButton(page)).toBeEnabled();
  });

  test('SS-3 without a Gemini key Normal is disabled with a plain hint that says nothing about why', async ({ page }) => {
    await page.goto('/');
    await mode(page, 'Bot').click();

    await expect(level(page, 'Normal')).toBeDisabled();
    await expect(level(page, 'Hard')).toBeEnabled();
    await expect(page.getByRole('group', { name: 'Difficulty' })).toContainText('Not available right now');
    await expect(page.locator('body')).not.toContainText(/gemini|api key|\bkey\b|server|503/i);
  });

  test('SS-4 when the availability check fails the player is told plainly and can retry', async ({ page }) => {
    await page.route('**/api/bots', (route) => route.abort());
    await page.goto('/');
    await expect(page.getByText("Can't connect right now. Check your connection and try again.")).toBeVisible();
    await mode(page, 'Friend').click();
    await expect(startButton(page)).toBeEnabled();

    await page.unroute('**/api/bots');
    await page.getByRole('button', { name: 'Retry' }).click();

    await expect(page.getByText("Can't connect right now")).toHaveCount(0);
    await mode(page, 'Bot').click();
    await expect(level(page, 'Hard')).toBeEnabled();
  });
});

test.describe('starting (SS-6 – SS-8)', () => {
  test('SS-6 / SS-7 a Friend game: countdown, then the created game opens', async ({ page, request }) => {
    await page.goto('/');
    await mode(page, 'Friend').click();

    await startButton(page).click();
    await expect(countdown(page)).toHaveText('3');
    await expect(startButton(page)).toHaveCount(0); // the countdown replaces the choices (NG-4)
    await expect(mode(page, 'Friend')).toHaveCount(0);
    await expect(countdown(page)).toHaveText('Go', { timeout: 10_000 });
    await expect(page).toHaveURL(gameUrl, { timeout: 10_000 });

    const game = await (await request.get(`/api/games/${await gameIdFrom(page)}`)).json();
    expect(game.mode).toBe('VsFriend');
    await expect(page.getByRole('group', { name: 'Board' })).toBeVisible();
  });

  test('SS-7 a Hard bot game is created with the chosen mode and difficulty', async ({ page, request }) => {
    await page.goto('/');
    await mode(page, 'Bot').click();
    await level(page, 'Hard').click();

    await startButton(page).click();
    await expect(page).toHaveURL(gameUrl, { timeout: 15_000 });

    const game = await (await request.get(`/api/games/${await gameIdFrom(page)}`)).json();
    expect(game.mode).toBe('VsBot');
    expect(game.difficulty).toBe('Hard');
  });

  test('SS-7 pressing Start twice creates exactly one game', async ({ page }) => {
    const creates: string[] = [];
    page.on('request', (r) => {
      if (r.method() === 'POST' && new URL(r.url()).pathname === '/api/games') creates.push(r.url());
    });
    await page.goto('/');
    await mode(page, 'Friend').click();

    await startButton(page).dblclick();
    await expect(page).toHaveURL(gameUrl, { timeout: 15_000 });

    expect(creates).toHaveLength(1);
  });
});

test.describe('failures (SS-9)', () => {
  test('SS-9 a 503 stops the countdown at once and explains in plain words', async ({ page }) => {
    await page.route('**/api/bots', (route) =>
      route.fulfill({ json: [{ difficulty: 'Normal', available: true }, { difficulty: 'Hard', available: true }] }),
    );
    await page.route('**/api/games', (route) =>
      route.request().method() === 'POST'
        ? route.fulfill({ status: 503, contentType: 'application/problem+json', body: '{"title":"Bot unavailable","detail":"Gemini key missing"}' })
        : route.continue(),
    );
    await page.goto('/');
    await mode(page, 'Bot').click();
    await level(page, 'Normal').click();

    await startButton(page).click();

    await expect(page.getByRole('alert')).toContainText('The Normal bot is not available right now. Pick another difficulty.');
    await expect(countdown(page)).toHaveText('');
    await expect(level(page, 'Normal')).toBeDisabled();
    await expect(level(page, 'Hard')).toBeEnabled();
    await expect(page).toHaveURL(/\/$/);
    await expect(page.locator('body')).not.toContainText(/gemini|key missing|503|unavailable"/i);
  });

  test('SS-9 any other failure says "Could not start the game. Try again." and Start works again', async ({ page }) => {
    await page.route('**/api/games', (route) =>
      route.request().method() === 'POST' ? route.fulfill({ status: 500, body: 'stack trace' }) : route.continue(),
    );
    await page.goto('/');
    await mode(page, 'Friend').click();

    await startButton(page).click();

    await expect(page.getByRole('alert')).toContainText('Could not start the game. Try again.');
    await expect(page.locator('body')).not.toContainText(/stack trace|500/i);
    await expect(startButton(page)).toBeEnabled();
  });
});

test.describe('look and feel (SS-10 – SS-13)', () => {
  test('SS-10 the whole panel works with the keyboard', async ({ page }) => {
    await page.goto('/');

    await mode(page, 'Friend').focus();
    await page.keyboard.press('Tab'); // each card is a stop of its own
    await expect(mode(page, 'Bot')).toBeFocused();
    await page.keyboard.press('Enter');
    await expect(mode(page, 'Bot')).toHaveAttribute('aria-pressed', 'true');
    await expect(page.getByRole('group', { name: 'Difficulty' })).toBeVisible();
    await expect(level(page, 'Hard')).toBeEnabled(); // enabled once the availability answer has arrived (SS-3)

    await page.keyboard.press('Tab');
    await expect(level(page, 'Hard')).toBeFocused(); // Normal is disabled and skipped
    await page.keyboard.press('Enter');
    await expect(level(page, 'Hard')).toHaveAttribute('aria-pressed', 'true');
    await expect(startButton(page)).toBeEnabled(); // the page has caught up with the choice

    await page.keyboard.press('Tab');
    await expect(startButton(page)).toBeFocused();
    const ring = await startButton(page).evaluate((el) => {
      const s = getComputedStyle(el);
      return { style: s.outlineStyle, width: parseFloat(s.outlineWidth) };
    });
    expect(ring.style).not.toBe('none');
    expect(ring.width).toBeGreaterThan(0);

    await page.keyboard.press('Enter');
    await expect(countdown(page)).toHaveText('3');
  });

  for (const scheme of ['light', 'dark'] as const) {
    test.describe(`${scheme} theme`, () => {
      test.use({ colorScheme: scheme });

      test(`SS-11 no accessibility violations with the difficulty shown and while counting down (${scheme})`, async ({ page }) => {
        await page.goto('/');
        await mode(page, 'Bot').click();
        await level(page, 'Hard').click();
        const analyze = async () =>
          (await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa']).analyze()).violations.map(
            (v) => `${v.id}: ${v.nodes.map((n) => n.target.join(' ')).join(', ')}`,
          );

        expect(await analyze()).toEqual([]);

        await startButton(page).click();
        await expect(countdown(page)).toHaveText('3');
        expect(await analyze()).toEqual([]);
      });
    });
  }

  test.describe('reduced motion', () => {
    test.use({ reducedMotion: 'reduce' });

    test('SS-12 the countdown still counts but without animation', async ({ page }) => {
      await page.goto('/');
      await mode(page, 'Friend').click();

      await startButton(page).click();
      await expect(countdown(page)).toHaveText('3');
      const durations = await page.evaluate(() =>
        [...document.querySelectorAll('[role="status"], [role="status"] *')].flatMap((el) => {
          const s = getComputedStyle(el);
          return [s.animationDuration, s.transitionDuration];
        }),
      );

      expect(durations.length).toBeGreaterThan(0);
      for (const d of durations) expect(d.split(',').every((part) => parseFloat(part) === 0)).toBe(true);
      await expect(countdown(page)).toHaveText('2', { timeout: 3000 });
    });
  });

  test.describe('phone', () => {
    test.use({ viewport: { width: 390, height: 844 } });

    test('SS-13 nothing scrolls sideways and the options and Start are touch-sized', async ({ page }) => {
      await page.goto('/');
      await mode(page, 'Bot').click();
      await expect(page.getByRole('group', { name: 'Difficulty' })).toBeVisible();

      const overflow = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
      expect(overflow).toBeLessThanOrEqual(0);

      const heights = await page.locator('fieldset button, button').evaluateAll((els) =>
        els.filter((el) => (el as HTMLElement).offsetParent !== null).map((el) => el.getBoundingClientRect().height),
      );
      expect(heights.length).toBeGreaterThanOrEqual(5);
      for (const h of heights) expect(h).toBeGreaterThanOrEqual(43.5);
    });
  });
});
