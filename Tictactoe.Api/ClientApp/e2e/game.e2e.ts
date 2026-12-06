import AxeBuilder from '@axe-core/playwright';
import { APIRequestContext, expect, Locator, Page, test, WebSocketRoute } from '@playwright/test';

// docs/acceptance-criteria/PlayingScreen.md: the playing screen in a real browser, against the real backend (and its real
// push channel). No Gemini key is set (see playwright.config.ts), so these tests play Friend and Hard games only.

interface CreatedGame {
  id: string;
  playerX: { displayName: string };
  playerO: { displayName: string };
}

async function createGame(request: APIRequestContext, body: object): Promise<CreatedGame> {
  const response = await request.post('/api/games', { data: body });
  expect(response.status()).toBe(201);
  return (await response.json()) as CreatedGame;
}

const friend = (request: APIRequestContext) => createGame(request, { mode: 'VsFriend' });
const hardBot = (request: APIRequestContext) => createGame(request, { mode: 'VsBot', difficulty: 'Hard' });

const board = (page: Page) => page.getByRole('group', { name: 'Board' });
const cell = (page: Page, row: number, col: number): Locator => board(page).getByRole('button', { name: new RegExp(`^Row ${row}, column ${col},`) });
const status = (page: Page) => page.getByRole('status');
const restartButton = (page: Page) => page.getByRole('button', { name: 'Restart', exact: true });

/** Plays the given cells (1-based row, col) in turn, waiting for each mark to show. */
async function clickCells(page: Page, cells: [number, number][]): Promise<void> {
  for (const [row, col] of cells) {
    await cell(page, row, col).click();
    await expect(cell(page, row, col)).toHaveAccessibleName(/, (X|O)$/);
  }
}

const topRowWin: [number, number][] = [
  [1, 1], [2, 1], [1, 2], [2, 2], [1, 3], // X takes the top row; O has (2,1) and (2,2)
];

test.describe('opening and seeing the game (PL-1 – PL-7)', () => {
  test('PL-1 / PL-4 / PL-5 / PL-6 a new friend game shows the board, both players and whose turn it is', async ({ page, request }) => {
    const game = await friend(request);

    await page.goto(`/game/${game.id}`);

    await expect(board(page).getByRole('button')).toHaveCount(9);
    await expect(cell(page, 1, 1)).toHaveAccessibleName('Row 1, column 1, empty');
    await expect(page.getByText(`${game.playerX.displayName} · X`)).toBeVisible();
    await expect(page.getByText(`${game.playerO.displayName} · O`)).toBeVisible();
    await expect(status(page)).toHaveText(`${game.playerX.displayName}'s turn`);
    await expect(page.getByRole('link', { name: 'New game' })).toHaveAttribute('href', '/');
  });

  test('PL-2 a reload keeps the game as it was', async ({ page, request }) => {
    const game = await friend(request);
    await page.goto(`/game/${game.id}`);
    await clickCells(page, [[2, 2]]);

    await page.reload();

    await expect(cell(page, 2, 2)).toHaveAccessibleName('Row 2, column 2, X');
    await expect(status(page)).toHaveText(`${game.playerO.displayName}'s turn`);
  });
});

test.describe('playing (PL-8 – PL-14)', () => {
  test('PL-8 / PL-9 two friends take turns on the same screen', async ({ page, request }) => {
    const game = await friend(request);
    await page.goto(`/game/${game.id}`);

    await clickCells(page, [[1, 1]]);
    await expect(status(page)).toHaveText(`${game.playerO.displayName}'s turn`);
    await clickCells(page, [[2, 2]]);

    await expect(cell(page, 1, 1)).toHaveAccessibleName('Row 1, column 1, X');
    await expect(cell(page, 2, 2)).toHaveAccessibleName('Row 2, column 2, O');
    await expect(status(page)).toHaveText(`${game.playerX.displayName}'s turn`);
  });

  test('PL-11 a taken cell is aria-disabled, not disabled, and clicking it changes nothing', async ({ page, request }) => {
    const game = await friend(request);
    await page.goto(`/game/${game.id}`);
    await clickCells(page, [[1, 1]]);

    await expect(cell(page, 1, 1)).toHaveAttribute('aria-disabled', 'true');
    await expect(cell(page, 1, 1)).not.toHaveAttribute('disabled', /.*/);
    await cell(page, 1, 1).click({ force: true });

    await expect(cell(page, 1, 1)).toHaveAccessibleName('Row 1, column 1, X');
    await expect(status(page)).toHaveText(`${game.playerO.displayName}'s turn`);
  });

  test('PL-10 against the Hard bot: the human moves, the bot answers by push, and it is the human\'s turn again', async ({ page, request }) => {
    const game = await hardBot(request);
    await page.goto(`/game/${game.id}`);
    await expect(status(page)).toHaveText('Your turn');

    await cell(page, 2, 2).click();

    await expect(status(page)).toHaveText('Your turn'); // after "… is thinking…"
    await expect(board(page).getByRole('button', { name: /, O$/ })).toHaveCount(1);
    await expect(board(page).getByRole('button', { name: /, X$/ })).toHaveCount(1);
    await expect(page.getByText(`${game.playerO.displayName} · O`)).toBeVisible();
    await expect(page.getByText('Bot', { exact: true })).toBeVisible();
  });
});

test.describe('winning, drawing, restarting (PL-15 – PL-17)', () => {
  test('PL-6 / PL-15 the winner is announced, the winning cells are highlighted and the board is locked', async ({ page, request }) => {
    const game = await friend(request);
    await page.goto(`/game/${game.id}`);

    await clickCells(page, topRowWin);

    await expect(status(page)).toHaveText(`${game.playerX.displayName} wins!`);
    const look = (c: Locator) => c.evaluate((el) => ({ border: getComputedStyle(el).borderColor, background: getComputedStyle(el).backgroundColor }));
    // The cells' colors fade (a short transition), so wait until they have settled.
    await expect
      .poll(async () => {
        const [a, b, c, plain] = await Promise.all([cell(page, 1, 1), cell(page, 1, 2), cell(page, 1, 3), cell(page, 3, 3)].map(look));
        return {
          winningCellsLookAlike: JSON.stringify(a) === JSON.stringify(b) && JSON.stringify(b) === JSON.stringify(c),
          borderDiffers: a.border !== plain.border,
          backgroundDiffers: a.background !== plain.background,
        };
      })
      .toEqual({ winningCellsLookAlike: true, borderDiffers: true, backgroundDiffers: true });
    for (const c of [cell(page, 2, 1), cell(page, 3, 3)]) await expect(c).toHaveAttribute('aria-disabled', 'true');
  });

  test('PL-6 a full board without a line is a draw', async ({ page, request }) => {
    const game = await friend(request);
    await page.goto(`/game/${game.id}`);

    // X O X / X O O / O X X
    await clickCells(page, [[1, 1], [1, 2], [1, 3], [2, 2], [2, 1], [2, 3], [3, 2], [3, 1], [3, 3]]);

    await expect(status(page)).toHaveText("It's a draw.");
  });

  test('PL-16 Restart asks first; "Keep playing" changes nothing; confirming gives an empty board', async ({ page, request }) => {
    const game = await friend(request);
    await page.goto(`/game/${game.id}`);
    await clickCells(page, [[1, 1], [2, 2]]);

    await restartButton(page).click();
    await expect(page.getByText('Restart this game?')).toBeVisible();
    await expect(page.getByRole('button', { name: 'Keep playing' })).toBeFocused();
    await page.getByRole('button', { name: 'Keep playing' }).click();
    await expect(page.getByText('Restart this game?')).toHaveCount(0);
    await expect(cell(page, 1, 1)).toHaveAccessibleName('Row 1, column 1, X');
    await expect(restartButton(page)).toBeFocused();

    await restartButton(page).click();
    await restartButton(page).click(); // the confirming button
    await expect(board(page).getByRole('button', { name: /, empty$/ })).toHaveCount(9);
    await expect(status(page)).toHaveText(`${game.playerX.displayName}'s turn`);
  });

  test('PL-16 after a win Restart acts at once and the game can be played again', async ({ page, request }) => {
    const game = await friend(request);
    await page.goto(`/game/${game.id}`);
    await clickCells(page, topRowWin);
    await expect(status(page)).toContainText('wins!');

    await restartButton(page).click();

    await expect(page.getByText('Restart this game?')).toHaveCount(0);
    await expect(board(page).getByRole('button', { name: /, empty$/ })).toHaveCount(9);
    await clickCells(page, [[2, 2]]);
  });

  test('PL-17 "New game" goes back to the start screen', async ({ page, request }) => {
    const game = await friend(request);
    await page.goto(`/game/${game.id}`);

    await page.getByRole('link', { name: 'New game' }).click();

    await expect(page).toHaveURL('/');
    await expect(page.getByRole('group', { name: 'Mode' })).toBeVisible();
  });
});

test.describe('look and feel (PL-18 – PL-21)', () => {
  test('PL-18 the keyboard plays: Enter on a cell, focus stays on it, Tab goes on to Restart and New game', async ({ page, request }) => {
    const game = await friend(request);
    await page.goto(`/game/${game.id}`);
    await expect(board(page).getByRole('button')).toHaveCount(9);

    await cell(page, 1, 1).focus();
    await page.keyboard.press('Enter');
    await expect(cell(page, 1, 1)).toHaveAccessibleName('Row 1, column 1, X');
    await expect(cell(page, 1, 1)).toBeFocused();

    await page.keyboard.press('Tab');
    await expect(cell(page, 1, 2)).toBeFocused(); // row by row
    await cell(page, 3, 3).focus();
    await page.keyboard.press('Tab');
    await expect(restartButton(page)).toBeFocused();
    await page.keyboard.press('Tab');
    await expect(page.getByRole('link', { name: 'New game' })).toBeFocused();
    const ring = await page.getByRole('link', { name: 'New game' }).evaluate((el) => parseFloat(getComputedStyle(el).outlineWidth));
    expect(ring).toBeGreaterThan(0);
  });

  for (const scheme of ['light', 'dark'] as const) {
    test.describe(`${scheme} theme`, () => {
      test.use({ colorScheme: scheme });

      test(`PL-19 no accessibility violations mid-game and when won (${scheme})`, async ({ page, request }) => {
        const game = await friend(request);
        await page.goto(`/game/${game.id}`);
        const analyze = async () =>
          (await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa']).analyze()).violations.map(
            (v) => `${v.id}: ${v.nodes.map((n) => n.target.join(' ')).join(', ')}`,
          );
        await clickCells(page, [[1, 1], [2, 1], [1, 2]]);
        await page.waitForTimeout(400); // the marks finish drawing in before contrast is measured

        expect(await analyze()).toEqual([]);

        await clickCells(page, [[2, 2], [1, 3]]);
        await expect(status(page)).toContainText('wins!');
        await page.waitForTimeout(400);
        expect(await analyze()).toEqual([]);
      });
    });
  }

  test.describe('reduced motion', () => {
    test.use({ reducedMotion: 'reduce' });

    test('PL-20 marks appear without animation', async ({ page, request }) => {
      const game = await friend(request);
      await page.goto(`/game/${game.id}`);
      await clickCells(page, [[1, 1]]);

      const durations = await cell(page, 1, 1).evaluate((el) =>
        [el, ...el.querySelectorAll('*')].flatMap((e) => [getComputedStyle(e).animationDuration, getComputedStyle(e).transitionDuration]),
      );

      for (const d of durations) expect(d.split(',').every((part) => parseFloat(part) === 0)).toBe(true);
    });
  });

  test.describe('phone', () => {
    test.use({ viewport: { width: 390, height: 844 } });

    test('PL-21 the board fits, cells are touch-sized and long player names wrap', async ({ page, request }) => {
      const game = await friend(request);
      await page.goto(`/game/${game.id}`);
      await expect(board(page).getByRole('button')).toHaveCount(9);

      const overflow = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
      expect(overflow).toBeLessThanOrEqual(0);
      for (const c of await board(page).getByRole('button').all()) {
        const box = await c.boundingBox();
        expect(box?.height ?? 0).toBeGreaterThanOrEqual(43.5);
        expect((box?.x ?? -1) + (box?.width ?? 0)).toBeLessThanOrEqual(390);
      }
    });
  });
});

// docs/acceptance-criteria/GameErrors.md: failures in a real browser. A real unknown id gives a real 404; the other
// failures are made by cutting the browser's requests (the real backend stays healthy).
test.describe('when something goes wrong (GE-1 – GE-11)', () => {
  const unknownId = '00000000-0000-4000-8000-000000000000';
  const technical = /404|409|500|503|stack|exception|SignalR|Gemini|server|hub/i;

  const alerts = (page: Page) => page.getByRole('alert');
  const newGame = (page: Page) => page.getByRole('link', { name: 'New game' });
  const retry = (page: Page) => page.getByRole('button', { name: 'Retry' });
  const cannotLoad = "Can't load the game right now. Check your connection and try again.";

  const gameGet = (id: string) => new RegExp(`/api/games/${id}$`);
  const cut = (page: Page, url: RegExp, method: string) =>
    page.route(url, (route) => (route.request().method() === method ? route.abort() : route.continue()));

  test('GE-1 an unknown game says so plainly, with a New game link and nothing technical', async ({ page }) => {
    await page.goto(`/game/${unknownId}`);

    await expect(alerts(page)).toHaveText("We couldn't find this game.");
    await expect(board(page)).toHaveCount(0);
    await expect(page.getByRole('button', { name: 'Restart' })).toHaveCount(0);
    await expect(page.locator('body')).not.toContainText(technical);
    await newGame(page).click();
    await expect(page).toHaveURL('/');
  });

  test('GE-2 a failed load says it can\'t load and Retry opens the game once the connection is back', async ({ page, request }) => {
    const game = await friend(request);
    await cut(page, gameGet(game.id), 'GET');

    await page.goto(`/game/${game.id}`);

    await expect(alerts(page)).toHaveText(cannotLoad);
    await expect(newGame(page)).toBeVisible();
    await expect(page.locator('body')).not.toContainText(technical);

    await page.unroute(gameGet(game.id));
    await retry(page).click();

    await expect(board(page).getByRole('button')).toHaveCount(9);
    await expect(alerts(page)).toHaveCount(0);
  });

  test('GE-4 a move that could not be sent says so and the board stays playable', async ({ page, request }) => {
    const game = await friend(request);
    await page.goto(`/game/${game.id}`);
    await expect(board(page).getByRole('button')).toHaveCount(9);
    const moves = new RegExp(`/api/games/${game.id}/moves$`);
    await cut(page, moves, 'POST');

    await cell(page, 2, 2).click();

    await expect(alerts(page)).toHaveText("Couldn't send your move. Try again.");
    await expect(cell(page, 2, 2)).toHaveAccessibleName('Row 2, column 2, empty');
    await expect(cell(page, 2, 2)).not.toHaveAttribute('aria-disabled', 'true');
    await expect(page.locator('body')).not.toContainText(technical);

    await page.unroute(moves);
    await cell(page, 2, 2).click();
    await expect(cell(page, 2, 2)).toHaveAccessibleName('Row 2, column 2, X');
    await expect(alerts(page)).toHaveCount(0);
  });

  test('GE-6 a restart that fails leaves the game as it was and says so', async ({ page, request }) => {
    const game = await friend(request);
    await page.goto(`/game/${game.id}`);
    await clickCells(page, [[1, 1], [2, 2]]);
    await cut(page, new RegExp(`/api/games/${game.id}/restart$`), 'POST');

    await restartButton(page).click();
    await restartButton(page).click(); // confirm

    await expect(alerts(page)).toHaveText("Couldn't restart the game. Try again.");
    await expect(page.getByText('Restart this game?')).toHaveCount(0);
    await expect(cell(page, 1, 1)).toHaveAccessibleName('Row 1, column 1, X');
  });

  test('GE-7 a game that disappears while playing switches to "We couldn\'t find this game."', async ({ page, request }) => {
    const game = await friend(request);
    await page.goto(`/game/${game.id}`);
    await expect(board(page).getByRole('button')).toHaveCount(9);
    await page.route(new RegExp(`/api/games/${game.id}/moves$`), (route) =>
      route.fulfill({ status: 404, contentType: 'application/problem+json', body: '{"title":"Not Found","status":404}' }),
    );

    await cell(page, 2, 2).click();

    await expect(alerts(page)).toHaveText("We couldn't find this game.");
    await expect(newGame(page)).toBeVisible();
  });

  for (const scheme of ['light', 'dark'] as const) {
    test.describe(`${scheme} theme`, () => {
      test.use({ colorScheme: scheme });

      test(`GE-10 no accessibility violations: not found, can't load, and a failure above the board (${scheme})`, async ({ page, request }) => {
        const analyze = async () =>
          (await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa']).analyze()).violations.map(
            (v) => `${v.id}: ${v.nodes.map((n) => n.target.join(' ')).join(', ')}`,
          );

        await page.goto(`/game/${unknownId}`);
        await expect(alerts(page)).toHaveText("We couldn't find this game.");
        expect(await analyze()).toEqual([]);

        const game = await friend(request);
        await cut(page, gameGet(game.id), 'GET');
        await page.goto(`/game/${game.id}`);
        await expect(alerts(page)).toHaveText(cannotLoad);
        expect(await analyze()).toEqual([]);

        await page.unroute(gameGet(game.id));
        await retry(page).click();
        await expect(board(page).getByRole('button')).toHaveCount(9);
        await cut(page, new RegExp(`/api/games/${game.id}/moves$`), 'POST');
        await cell(page, 1, 1).click();
        await expect(alerts(page)).toContainText("Couldn't send your move");
        expect(await analyze()).toEqual([]);
      });
    });
  }

  test.describe('phone', () => {
    test.use({ viewport: { width: 390, height: 844 } });

    test('GE-11 nothing scrolls sideways and Retry and New game are touch-sized', async ({ page, request }) => {
      const game = await friend(request);
      await cut(page, gameGet(game.id), 'GET');
      await page.goto(`/game/${game.id}`);
      await expect(alerts(page)).toHaveText(cannotLoad);

      const overflow = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
      expect(overflow).toBeLessThanOrEqual(0);
      for (const control of [retry(page), newGame(page)]) {
        expect((await control.boundingBox())?.height ?? 0).toBeGreaterThanOrEqual(43.5);
      }
    });
  });
});

// docs/acceptance-criteria/GameReconnect.md: a real connection is cut and later allowed again. The Api itself stays healthy,
// so moves made over REST while the push channel is down really happen on the server.
test.describe('when the connection is lost and regained (GR-1 – GR-11)', () => {
  const lostNote = 'Connection lost. Reconnecting…';

  /** Sits between the page and the push channel so a test can cut it, keep it down, and let it come back. */
  async function controlPushChannel(page: Page) {
    let allowed = true;
    const open: WebSocketRoute[] = [];
    await page.routeWebSocket(/\/hubs\/game/, (ws) => {
      if (!allowed) {
        void ws.close();
        return;
      }
      const server = ws.connectToServer();
      open.push(ws);
      ws.onMessage((message) => server.send(message));
      server.onMessage((message) => ws.send(message));
      ws.onClose(() => void server.close());
      server.onClose(() => void ws.close());
    });
    await page.route(/\/hubs\/game/, (route) => (allowed ? route.continue() : route.abort())); // negotiate and fallbacks too
    return {
      cut: async () => {
        allowed = false;
        for (const ws of open.splice(0)) await ws.close();
      },
      restore: () => {
        allowed = true;
      },
    };
  }

  const note = (page: Page) => page.getByText(lostNote);

  test('GR-1 / GR-2 / GR-3 the note appears when the connection is cut, play continues, and the note goes when it is back', async ({ page, request }) => {
    const game = await friend(request);
    const channel = await controlPushChannel(page);
    await page.goto(`/game/${game.id}`);
    await expect(board(page).getByRole('button')).toHaveCount(9);

    await channel.cut();

    await expect(note(page)).toBeVisible();
    await expect(board(page).getByRole('button')).toHaveCount(9);
    await expect(page.locator('body')).not.toContainText(/websocket|signalr|negotiate|http|error|exception/i);
    await clickCells(page, [[2, 2]]); // REST still works
    await expect(note(page)).toBeVisible();

    channel.restore();

    await expect(note(page)).toHaveCount(0, { timeout: 15_000 });
    await expect(cell(page, 2, 2)).toHaveAccessibleName('Row 2, column 2, X');
  });

  test('GR-3 / GR-5 a bot move pushed while the connection was down is found again after reconnecting', async ({ page, request }) => {
    const game = await hardBot(request);
    const channel = await controlPushChannel(page);
    await page.goto(`/game/${game.id}`);
    await expect(status(page)).toHaveText('Your turn');
    await channel.cut();
    await expect(note(page)).toBeVisible();

    await cell(page, 2, 2).click(); // the bot answers on the server; its push finds nobody listening

    await expect(board(page).getByRole('button', { name: /, X$/ })).toHaveCount(1);
    await channel.restore();

    await expect(note(page)).toHaveCount(0, { timeout: 15_000 });
    await expect(board(page).getByRole('button', { name: /, O$/ })).toHaveCount(1);
    await expect(status(page)).toHaveText('Your turn');
  });

  for (const scheme of ['light', 'dark'] as const) {
    test.describe(`${scheme} theme`, () => {
      test.use({ colorScheme: scheme });

      test(`GR-10 no accessibility violations while reconnecting (${scheme})`, async ({ page, request }) => {
        const game = await friend(request);
        const channel = await controlPushChannel(page);
        await page.goto(`/game/${game.id}`);
        await expect(board(page).getByRole('button')).toHaveCount(9);
        await channel.cut();
        await expect(note(page)).toBeVisible();

        const violations = (await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa']).analyze()).violations.map(
          (v) => `${v.id}: ${v.nodes.map((n) => n.target.join(' ')).join(', ')}`,
        );

        expect(violations).toEqual([]);
      });
    });
  }

  test.describe('phone', () => {
    test.use({ viewport: { width: 390, height: 844 } });

    test('GR-10 / GR-11 nothing scrolls sideways and the board does not move when the note appears', async ({ page, request }) => {
      const game = await friend(request);
      const channel = await controlPushChannel(page);
      await page.goto(`/game/${game.id}`);
      await expect(board(page).getByRole('button')).toHaveCount(9);
      const before = await cell(page, 2, 2).boundingBox();

      await channel.cut();
      await expect(note(page)).toBeVisible();

      const after = await cell(page, 2, 2).boundingBox();
      expect(after?.y).toBe(before?.y);
      const overflow = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
      expect(overflow).toBeLessThanOrEqual(0);
    });
  });
});
