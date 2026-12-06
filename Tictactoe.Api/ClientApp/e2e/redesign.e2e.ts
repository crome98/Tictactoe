import { expect, Locator, Page, test } from '@playwright/test';

// docs/acceptance-criteria/NewGameRedesign.md (NG-1 – NG-7, TH-14, MB-1 – MB-4): the new game panel, control edges and
// phone sizes in a real browser, against the real backend (no Gemini key: Normal is unavailable, Hard and Friend work).

/** A difficulty option: a button (NG-2). */
const level = (page: Page, name: 'Normal' | 'Hard') => page.getByRole('button', { name: new RegExp(`^${name}`) });
/** A mode card: a button (NG-1). */
const mode = (page: Page, name: 'Friend' | 'Bot') => page.getByRole('button', { name: new RegExp(`^${name}`) });
const startButton = (page: Page) => page.getByRole('button', { name: 'Start', exact: true });
const panel = (page: Page) => page.getByRole('region', { name: 'New game' });
const countdown = (page: Page) => page.getByRole('status');

const friendLine = 'Enjoy a good time with your friend!';
const noChoiceLine = 'Choose who you want to play against.';

async function box(locator: Locator) {
  const b = await locator.boundingBox();
  if (!b) throw new Error('not visible');
  return b;
}

async function layout(page: Page) {
  return { panel: await box(panel(page)), start: await box(startButton(page)) };
}

// ---- NG-1 – NG-7 ----------------------------------------------------------------------------------------------------

test.describe('the new game panel (NG-1 – NG-7)', () => {
  test('NG-2 switching between no choice, Friend and Bot changes only what the space shows, not any size or position', async ({ page }) => {
    await page.goto('/');
    await expect(page.getByText(noChoiceLine)).toBeVisible();
    const none = await layout(page);

    await mode(page, 'Friend').click();
    await expect(page.getByText(friendLine)).toBeVisible();
    await expect(page.getByRole('group', { name: 'Difficulty' })).toHaveCount(0);
    const friend = await layout(page);

    await mode(page, 'Bot').click();
    await expect(page.getByRole('group', { name: 'Difficulty' })).toBeVisible();
    await expect(level(page, 'Hard')).toBeEnabled(); // the availability answer has arrived
    const bot = await layout(page);

    await mode(page, 'Friend').click();
    await expect(page.getByText(friendLine)).toBeVisible();
    const friendAgain = await layout(page);

    for (const state of [friend, bot, friendAgain]) {
      expect(state.panel.height).toBeCloseTo(none.panel.height, 0);
      expect(state.start.y).toBeCloseTo(none.start.y, 0);
      expect(state.start.height).toBeCloseTo(none.start.height, 0);
    }
  });

  test('NG-1 the chosen card is marked by more than color: a thicker edge', async ({ page }) => {
    await page.goto('/');
    const edge = (locator: Locator) => locator.evaluate((el) => parseFloat(getComputedStyle(el).borderTopWidth));

    await mode(page, 'Friend').click();
    await expect(mode(page, 'Friend')).toHaveAttribute('aria-pressed', 'true'); // the page has caught up with the choice

    expect(await edge(mode(page, 'Friend'))).toBeGreaterThan(await edge(mode(page, 'Bot')));
    expect((await box(mode(page, 'Friend'))).height).toBeGreaterThanOrEqual(43.5);
  });

  test('NG-3 Start is as wide as the panel, at least 44 px high and below the choices', async ({ page }) => {
    await page.goto('/');
    await mode(page, 'Friend').click();

    const { panel: p, start } = await layout(page);

    expect(start.width).toBeGreaterThan(p.width * 0.8);
    expect(start.height).toBeGreaterThanOrEqual(43.5);
    expect(start.y).toBeGreaterThan((await box(mode(page, 'Friend'))).y);
  });

  test('NG-4 the countdown replaces the choices in a panel of the same height', async ({ page }) => {
    await page.goto('/');
    await mode(page, 'Friend').click();
    const before = (await layout(page)).panel;

    await startButton(page).click();
    await expect(countdown(page)).toHaveText('3');

    await expect(mode(page, 'Friend')).toHaveCount(0);
    await expect(startButton(page)).toHaveCount(0);
    expect((await box(panel(page))).height).toBeCloseTo(before.height, 0);
  });

  test('NG-6 Tab goes through both cards, the difficulty buttons in Bot mode only, then Start', async ({ page }) => {
    await page.goto('/');
    await mode(page, 'Friend').focus();
    await page.keyboard.press('Enter');
    await expect(mode(page, 'Friend')).toHaveAttribute('aria-pressed', 'true');
    await page.keyboard.press('Tab');
    await expect(mode(page, 'Bot')).toBeFocused();
    await expect(startButton(page)).toBeEnabled(); // the page has caught up with the choice
    await page.keyboard.press('Tab');
    await expect(startButton(page)).toBeFocused(); // Friend: no difficulty to stop at

    await mode(page, 'Bot').focus();
    await page.keyboard.press('Space');
    await expect(level(page, 'Hard')).toBeEnabled();
    await page.keyboard.press('Tab');
    await expect(level(page, 'Hard')).toBeFocused(); // Normal is disabled and skipped
    await page.keyboard.press('Space');
    await expect(level(page, 'Hard')).toHaveAttribute('aria-pressed', 'true');
    await page.keyboard.press('Tab');
    await expect(startButton(page)).toBeFocused();
  });
});

// ---- TH-14: the edge of every control is at least 3:1 against the panel behind it ---------------------------------

/** WCAG contrast of a control's edge (its border, or its fill when it has no border) against the theme's surface color. */
async function edgeContrasts(page: Page, selector: string): Promise<number[]> {
  return page.locator(selector).evaluateAll((elements) => {
    const rgb = (css: string): [number, number, number, number] => {
      const hex = /^#([0-9a-f]{6})$/i.exec(css.trim());
      if (hex) return [parseInt(hex[1].slice(0, 2), 16), parseInt(hex[1].slice(2, 4), 16), parseInt(hex[1].slice(4, 6), 16), 1];
      const m = /^rgba?\(([^)]+)\)$/.exec(css.trim());
      if (!m) throw new Error(`Unexpected color: ${css}`);
      const [r, g, b, a] = m[1].split(/[,\s/]+/).filter(Boolean).map(Number);
      return [r, g, b, a ?? 1];
    };
    const channel = (v: number) => {
      const c = v / 255;
      return c <= 0.03928 ? c / 12.92 : Math.pow((c + 0.055) / 1.055, 2.4);
    };
    const luminance = (c: number[]) => 0.2126 * channel(c[0]) + 0.7152 * channel(c[1]) + 0.0722 * channel(c[2]);
    const surface = rgb(getComputedStyle(document.documentElement).getPropertyValue('--color-surface'));
    return elements.map((el) => {
      const style = getComputedStyle(el);
      const hasBorder = parseFloat(style.borderTopWidth) > 0 && style.borderTopStyle !== 'none';
      const edge = rgb(hasBorder ? style.borderTopColor : style.backgroundColor);
      const blended = edge.slice(0, 3).map((v, i) => v * edge[3] + surface[i] * (1 - edge[3]));
      const [a, b] = [luminance(blended), luminance(surface)];
      return (Math.max(a, b) + 0.05) / (Math.min(a, b) + 0.05);
    });
  });
}

for (const scheme of ['light', 'dark'] as const) {
  test.describe(`control edges, ${scheme} theme (TH-14)`, () => {
    test.use({ colorScheme: scheme });

    test(`TH-14 start screen: mode cards, difficulty options, Start and the toggle are at least 3:1 (${scheme})`, async ({ page }) => {
      await page.goto('/');
      await mode(page, 'Bot').click();
      await expect(level(page, 'Hard')).toBeEnabled();
      await level(page, 'Hard').click();

      const found = {
        cards: await edgeContrasts(page, 'fieldset button.card'),
        difficulty: await edgeContrasts(page, 'fieldset button.segment:not(:disabled)'),
        start: await edgeContrasts(page, 'button:has-text("Start")'),
        toggle: await edgeContrasts(page, 'button[aria-label^="Switch to"]'),
      };

      for (const [kind, values] of Object.entries(found)) {
        expect(values.length, `${kind} controls found`).toBeGreaterThan(0);
        for (const ratio of values) expect(ratio, `${kind} edge contrast`).toBeGreaterThanOrEqual(3);
      }
    });

    test(`TH-14 playing screen: cells, Restart, New game and player chips are at least 3:1 (${scheme})`, async ({ page, request }) => {
      const game = await (await request.post('/api/games', { data: { mode: 'VsFriend' } })).json();
      await page.goto(`/game/${game.id}`);
      await expect(page.getByRole('group', { name: 'Board' }).getByRole('button')).toHaveCount(9);

      const found = {
        cells: await edgeContrasts(page, '[aria-label="Board"] button'),
        restart: await edgeContrasts(page, 'button:has-text("Restart")'),
        newGame: await edgeContrasts(page, 'a:has-text("New game")'),
        chips: await edgeContrasts(page, 'li'),
      };

      for (const [kind, values] of Object.entries(found)) {
        expect(values.length, `${kind} found`).toBeGreaterThan(0);
        for (const ratio of values) expect(ratio, `${kind} edge contrast`).toBeGreaterThanOrEqual(3);
      }
    });
  });
}

// ---- MB-1 – MB-4: phones ------------------------------------------------------------------------------------------

const portraits = [
  { width: 360, height: 740 },
  { width: 390, height: 844 },
  { width: 430, height: 932 },
];

const sidewaysOverflow = (page: Page) => page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);

/** Every visible tap target is at least 44 px high and inside the screen's width. */
async function expectTapTargetsFit(page: Page, selector: string, width: number): Promise<void> {
  const boxes = await page.locator(selector).evaluateAll((els) =>
    els
      .filter((el) => (el as HTMLElement).offsetParent !== null)
      .map((el) => {
        const r = el.getBoundingClientRect();
        return { height: r.height, right: r.right, left: r.left };
      }),
  );
  expect(boxes.length).toBeGreaterThan(0);
  for (const b of boxes) {
    expect(b.height).toBeGreaterThanOrEqual(43.5);
    expect(b.left).toBeGreaterThanOrEqual(0);
    expect(b.right).toBeLessThanOrEqual(width);
  }
}

for (const size of portraits) {
  test.describe(`phone ${size.width} × ${size.height}`, () => {
    test.use({ viewport: size });

    test(`MB-1 start screen: nothing scrolls sideways and every control fits and is tap-sized (${size.width})`, async ({ page }) => {
      await page.goto('/');
      await mode(page, 'Bot').click();
      await expect(level(page, 'Hard')).toBeEnabled();

      expect(await sidewaysOverflow(page)).toBeLessThanOrEqual(0);
      await expectTapTargetsFit(page, 'fieldset button, button', size.width);
    });

    test(`MB-1 playing screen: in progress and won both fit and are tap-sized (${size.width})`, async ({ page, request }) => {
      const game = await (await request.post('/api/games', { data: { mode: 'VsFriend' } })).json();
      await page.goto(`/game/${game.id}`);
      const board = page.getByRole('group', { name: 'Board' });
      await expect(board.getByRole('button')).toHaveCount(9);
      expect(await sidewaysOverflow(page)).toBeLessThanOrEqual(0);
      await expectTapTargetsFit(page, '[aria-label="Board"] button, button, a.secondary', size.width);

      for (const [r, c] of [[1, 1], [2, 1], [1, 2], [2, 2], [1, 3]]) {
        await board.getByRole('button', { name: new RegExp(`^Row ${r}, column ${c},`) }).click();
        await expect(board.getByRole('button', { name: new RegExp(`^Row ${r}, column ${c}, (X|O)`) })).toBeVisible();
      }
      await expect(page.getByRole('status')).toContainText('wins!');
      expect(await sidewaysOverflow(page)).toBeLessThanOrEqual(0);
      await expectTapTargetsFit(page, '[aria-label="Board"] button, button, a.secondary', size.width);
    });
  });
}

test.describe('phone landscape 844 × 390', () => {
  test.use({ viewport: { width: 844, height: 390 } });

  test('MB-4 the whole game is visible without scrolling: board, status and both buttons', async ({ page, request }) => {
    const game = await (await request.post('/api/games', { data: { mode: 'VsFriend' } })).json();
    await page.goto(`/game/${game.id}`);
    const board = page.getByRole('group', { name: 'Board' });
    await expect(board.getByRole('button')).toHaveCount(9);

    expect(await sidewaysOverflow(page)).toBeLessThanOrEqual(0);
    const verticalOverflow = await page.evaluate(() => document.documentElement.scrollHeight - document.documentElement.clientHeight);
    expect(verticalOverflow).toBeLessThanOrEqual(0);
    for (const locator of [board, page.getByRole('status'), page.getByRole('button', { name: 'Restart', exact: true }), page.getByRole('link', { name: 'New game' })]) {
      const b = await box(locator);
      expect(b.y).toBeGreaterThanOrEqual(0);
      expect(b.y + b.height).toBeLessThanOrEqual(390);
    }
    const cellBox = await box(board.getByRole('button').first());
    expect(cellBox.height).toBeGreaterThanOrEqual(43.5);
  });

  test('MB-4 in portrait the playing screen stays one column (the board is above the buttons)', async ({ page, request }) => {
    await page.setViewportSize({ width: 390, height: 844 });
    const game = await (await request.post('/api/games', { data: { mode: 'VsFriend' } })).json();
    await page.goto(`/game/${game.id}`);

    const board = await box(page.getByRole('group', { name: 'Board' }));
    const restart = await box(page.getByRole('button', { name: 'Restart', exact: true }));

    expect(restart.y).toBeGreaterThan(board.y + board.height - 1);
  });
});

test.describe('page setup for phones (MB-2, MB-3)', () => {
  test('MB-2 the page covers the whole screen so safe-area insets can be used', async ({ page }) => {
    await page.goto('/');

    await expect(page.locator('meta[name="viewport"]')).toHaveAttribute('content', /viewport-fit=cover/);
  });

  test('MB-3 buttons, cells and cards do not wait for a double-tap zoom', async ({ page, request }) => {
    const game = await (await request.post('/api/games', { data: { mode: 'VsFriend' } })).json();
    const touchAction = (locator: Locator) => locator.evaluate((el) => getComputedStyle(el).touchAction);

    await page.goto('/');
    expect(await touchAction(mode(page, 'Friend'))).toBe('manipulation');
    await mode(page, 'Friend').click();
    expect(await touchAction(startButton(page))).toBe('manipulation');

    await page.goto(`/game/${game.id}`);
    const board = page.getByRole('group', { name: 'Board' });
    expect(await touchAction(board.getByRole('button').first())).toBe('manipulation');
    expect(await touchAction(page.getByRole('button', { name: 'Restart', exact: true }))).toBe('manipulation');
  });

  test('MB-3 a press is shown by the control itself in its own shape, never by the browser\'s rectangular tap highlight', async ({ page, request }) => {
    const game = await (await request.post('/api/games', { data: { mode: 'VsFriend' } })).json();
    const highlight = (locator: Locator) => locator.evaluate((el) => getComputedStyle(el).getPropertyValue('-webkit-tap-highlight-color'));
    const transparent = /^(transparent|rgba\(0, 0, 0, 0\))$/;

    await page.goto('/');
    expect(await highlight(mode(page, 'Friend'))).toMatch(transparent);
    await mode(page, 'Bot').click();
    await expect(level(page, 'Hard')).toBeEnabled();
    expect(await highlight(level(page, 'Hard'))).toMatch(transparent);
    expect(await highlight(page.getByRole('button', { name: 'Start', exact: true }))).toMatch(transparent);

    await page.goto(`/game/${game.id}`);
    const board = page.getByRole('group', { name: 'Board' });
    expect(await highlight(board.getByRole('button').first())).toMatch(transparent);
    expect(await highlight(page.getByRole('link', { name: 'New game' }))).toMatch(transparent);
  });

  test('MB-3 while a card is pressed it shrinks a little, keeping its rounded corners', async ({ page }) => {
    await page.goto('/');
    const card = mode(page, 'Friend');
    const before = await box(card);

    const pressed = await card.boundingBox().then(async (b) => {
      await page.mouse.move((b?.x ?? 0) + (b?.width ?? 0) / 2, (b?.y ?? 0) + (b?.height ?? 0) / 2);
      await page.mouse.down();
      const during = await box(card);
      const radius = await card.evaluate((el) => parseFloat(getComputedStyle(el).borderTopLeftRadius));
      await page.mouse.up();
      return { during, radius };
    });

    expect(pressed.during.width).toBeLessThan(before.width);
    expect(pressed.radius).toBeGreaterThan(0);
  });
});
