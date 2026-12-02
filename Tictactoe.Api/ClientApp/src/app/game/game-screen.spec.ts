import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, TestRequest, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { aGame } from '../../testing/games';
import { MockGameHub } from '../../testing/mock-game-hub';
import { Difficulty, GameDto, GameMode, GameStatus, Marker, PlayerKind } from '../api/generated/api';
import { routes } from '../app.routes';
import { GameHub } from './game-hub';

// docs/acceptance-criteria/PlayingScreen.md (PL-1 – PL-18): what the player sees and does, the requests that go out,
// and what the server pushes. The push channel is a hand-written MockGameHub.
describe('Playing screen', () => {
  let http: HttpTestingController;
  let hub: MockGameHub;
  let harness: RouterTestingHarness;

  beforeEach(() => {
    hub = new MockGameHub();
    TestBed.configureTestingModule({
      providers: [provideRouter(routes), provideHttpClient(), provideHttpClientTesting(), { provide: GameHub, useValue: hub }],
    });
    http = TestBed.inject(HttpTestingController);
  });

  // ---- test data ----------------------------------------------------------------------------------------------------

  const cellsOf = (board: string): Marker[] =>
    [...board].map((c) => (c === 'X' ? Marker.X : c === 'O' ? Marker.O : Marker.None));

  /** A friend game. `board` is nine characters, row by row: X, O or '.'. */
  const friendGame = (board = '.........', overrides: Partial<GameDto> = {}): GameDto =>
    aGame({ cells: cellsOf(board), ...overrides });

  /** A game against the bot (Hard): the human is X "Swift Otter", the bot is O "Unit Kestrel". */
  const botGame = (board = '.........', overrides: Partial<GameDto> = {}): GameDto =>
    aGame({
      mode: GameMode.VsBot,
      difficulty: Difficulty.Hard,
      playerO: { id: 'p-o', displayName: 'Unit Kestrel', marker: Marker.O, kind: PlayerKind.Bot },
      cells: cellsOf(board),
      ...overrides,
    });

  const json = (value: unknown): Blob => new Blob([JSON.stringify(value)], { type: 'application/json' });
  const bodyOf = (request: TestRequest): unknown => JSON.parse(String(request.request.body));

  // ---- what the player sees and does ------------------------------------------------------------------------------

  const page = (): HTMLElement => harness.routeNativeElement as HTMLElement;
  const text = (): string => (page().textContent ?? '').replace(/\s+/g, ' ').trim();
  const status = (): string => (page().querySelector('[role="status"]')?.textContent ?? '').replace(/\s+/g, ' ').trim();

  const realMacrotask = (): Promise<void> =>
    new Promise((resolve) => {
      const channel = new MessageChannel();
      channel.port1.onmessage = () => {
        channel.port1.close();
        resolve();
      };
      channel.port2.postMessage(null);
    });

  /** Lets replies be read (the generated client uses FileReader), then renders. */
  async function settle(): Promise<void> {
    for (let i = 0; i < 4; i++) await realMacrotask();
    harness.detectChanges();
    await harness.fixture.whenStable();
  }

  const getUrl = (game: GameDto): string => `/api/games/${game.id}`;
  const post = (game: GameDto, what: 'moves' | 'restart' | 'bot-turn'): ((r: { method: string; url: string }) => boolean) =>
    (r) => r.method === 'POST' && r.url === `${getUrl(game)}/${what}`;

  /** Opens /game/{id} and answers the load. */
  async function openGame(game: GameDto): Promise<void> {
    harness = await RouterTestingHarness.create(`/game/${game.id}`);
    await settle();
    http.expectOne(getUrl(game)).flush(json(game));
    await settle();
  }

  /** The board's nine buttons, row by row. */
  const cells = (): HTMLButtonElement[] =>
    [...(page().querySelector('[role="group"][aria-label="Board"]')?.querySelectorAll('button') ?? [])];
  const cell = (row: number, col: number): HTMLButtonElement => cells()[row * 3 + col];
  const names = (): string[] => cells().map((c) => c.getAttribute('aria-label') ?? '');

  const button = (name: string): HTMLButtonElement | undefined =>
    [...page().querySelectorAll('button')].find((b) => (b.textContent ?? '').trim() === name);
  const playable = (c: HTMLButtonElement): boolean => c.getAttribute('aria-disabled') !== 'true';
  const highlighted = (): number[] => cells().flatMap((c, i) => (c.classList.contains('winning') ? [i] : []));

  /** Clicks a cell and answers the move with the given game. */
  async function play(row: number, col: number, answer: { accepted: boolean; rejection?: string; game: GameDto }, id: string): Promise<void> {
    cell(row, col).click();
    await settle();
    const request = http.expectOne((r) => r.method === 'POST' && r.url === `/api/games/${id}/moves`);
    request.flush(json({ rejection: undefined, ...answer }));
    await settle();
  }

  const noTechnicalWords = (shown: string): void => {
    for (const word of ['Gemini', 'API', '409', '500', 'status', 'HttpErrorResponse', 'CellOccupied', 'NotYourTurn', 'GameOver']) {
      expect(shown.toLowerCase()).not.toContain(word.toLowerCase());
    }
  };

  // ---- PL-1 – PL-3: opening and leaving ---------------------------------------------------------------------------

  it('PL-1 shows "Loading game…" first, then the game', async () => {
    const game = friendGame();
    harness = await RouterTestingHarness.create(`/game/${game.id}`);
    await settle();

    expect(status()).toBe('Loading game…');
    expect(cells()).toHaveLength(0);

    http.expectOne(getUrl(game)).flush(json(game));
    await settle();

    expect(status()).not.toContain('Loading');
    expect(cells()).toHaveLength(9);
  });

  it('PL-2 connects and joins the game before it asks for the game', async () => {
    const game = friendGame();
    const release = hub.holdJoin();
    harness = await RouterTestingHarness.create(`/game/${game.id}`);
    await settle();

    expect(hub.calls).toEqual(['connect', `join:${game.id}`]);
    http.expectNone(getUrl(game)); // not asked for until the join is done

    release();
    await settle();
    http.expectOne(getUrl(game)).flush(json(game));
    await settle();

    expect(cells()).toHaveLength(9);
  });

  it('PL-2 resumes the bot turn when the loaded game is on the bot\'s turn', async () => {
    const game = botGame('X........', { currentTurn: Marker.O, isBotTurn: true });
    await openGame(game);

    http.expectOne(post(game, 'bot-turn')).flush(new Blob([]), { status: 202, statusText: 'Accepted' });
    await settle();

    expect(status()).toBe('Unit Kestrel is thinking…');
  });

  it('PL-2 does not ask for a bot turn when it is the human\'s turn or a friend game', async () => {
    await openGame(friendGame('X........', { currentTurn: Marker.O }));

    http.expectNone((r) => r.url.endsWith('/bot-turn'));
  });

  it('PL-3 leaves the game and closes the connection when the player leaves the screen', async () => {
    const game = friendGame();
    await openGame(game);

    await harness.navigateByUrl('/');
    await settle();

    expect(hub.calls.slice(-2)).toEqual([`leave:${game.id}`, 'close']);
    http.match(() => true); // the start screen asks which bots exist; not under test here
  });

  // ---- PL-4 – PL-7: what the player sees ---------------------------------------------------------------------------

  it('PL-4 shows nine cells in a group named "Board", each named by place and content', async () => {
    await openGame(friendGame('X.O...O..'));

    expect(names()).toEqual([
      'Row 1, column 1, X',
      'Row 1, column 2, empty',
      'Row 1, column 3, O',
      'Row 2, column 1, empty',
      'Row 2, column 2, empty',
      'Row 2, column 3, empty',
      'Row 3, column 1, O',
      'Row 3, column 2, empty',
      'Row 3, column 3, empty',
    ]);
  });

  it('PL-5 shows both players with name and marker, the bot marked, and the player to move highlighted', async () => {
    await openGame(botGame('X........', { currentTurn: Marker.O, isBotTurn: true }));
    http.expectOne(post(botGame(), 'bot-turn')).flush(new Blob([]), { status: 202, statusText: 'Accepted' });
    await settle();

    const players = [...page().querySelectorAll('li')];
    const human = players.find((p) => (p.textContent ?? '').includes('Swift Otter'));
    const bot = players.find((p) => (p.textContent ?? '').includes('Unit Kestrel'));
    expect(human?.textContent?.replace(/\s+/g, ' ')).toContain('Swift Otter · X');
    expect(bot?.textContent?.replace(/\s+/g, ' ')).toContain('Unit Kestrel · O');
    expect(bot?.textContent).toContain('Bot');
    expect(human?.textContent).not.toContain('Bot');
    expect(human?.getAttribute('aria-current')).not.toBe('true');
    expect(bot?.getAttribute('aria-current')).toBe('true');
  });

  it('PL-5 highlights nobody when the game is over', async () => {
    await openGame(friendGame('XXXOO....', { status: GameStatus.Won, winnerId: 'p-x', winningCells: [0, 1, 2] }));

    expect(page().querySelectorAll('li[aria-current="true"]')).toHaveLength(0);
  });

  it.each([
    ['a friend game, X to move', friendGame(), 'Swift Otter\'s turn'],
    ['a friend game, O to move', friendGame('X........', { currentTurn: Marker.O }), 'Calm Heron\'s turn'],
    ['a friend game won by X', friendGame('XXXOO....', { status: GameStatus.Won, winnerId: 'p-x', winningCells: [0, 1, 2] }), 'Swift Otter wins!'],
    ['a friend game won by O', friendGame('XX.OOOX..', { status: GameStatus.Won, winnerId: 'p-o', winningCells: [3, 4, 5] }), 'Calm Heron wins!'],
    ['a draw', friendGame('XOXXOOOXX', { status: GameStatus.Draw }), 'It\'s a draw.'],
    ['a bot game, human to move', botGame(), 'Your turn'],
    ['a bot game won by the human', botGame('XXXOO....', { status: GameStatus.Won, winnerId: 'p-x', winningCells: [0, 1, 2] }), 'You win!'],
    ['a bot game won by the bot', botGame('XX.OOOX..', { status: GameStatus.Won, winnerId: 'p-o', winningCells: [3, 4, 5] }), 'Unit Kestrel wins.'],
    ['a bot game drawn', botGame('XOXXOOOXX', { status: GameStatus.Draw }), 'It\'s a draw.'],
  ])('PL-6 says in plain words what is happening: %s', async (_name, game, expected) => {
    await openGame(game);

    expect(status()).toContain(expected);
  });

  // ---- PL-8 – PL-11: playing ---------------------------------------------------------------------------------------

  it('PL-8 a click sends one move with the 0-based row and column, and shows the game from the answer', async () => {
    const game = friendGame();
    await openGame(game);

    cell(1, 2).click();
    await settle();
    const request = http.expectOne(post(game, 'moves'));
    expect(bodyOf(request)).toEqual({ row: 1, col: 2 });
    request.flush(json({ accepted: true, game: friendGame('.....X...', { currentTurn: Marker.O, version: 1 }) }));
    await settle();

    expect(cell(1, 2).getAttribute('aria-label')).toBe('Row 2, column 3, X');
  });

  it('PL-8 the board is not playable while the answer is awaited, so a double click sends one move', async () => {
    const game = friendGame();
    await openGame(game);

    cell(0, 0).click();
    cell(0, 0).click();
    cell(2, 2).click();
    await settle();

    expect(playable(cell(1, 1))).toBe(false);
    const requests = http.match(post(game, 'moves'));
    expect(requests).toHaveLength(1);
    requests[0].flush(json({ accepted: true, game: friendGame('X........', { currentTurn: Marker.O, version: 1 }) }));
    await settle();
    expect(playable(cell(1, 1))).toBe(true);
  });

  it('PL-9 in a friend game the answer to each move shows whose turn is next', async () => {
    const game = friendGame();
    await openGame(game);

    await play(0, 0, { accepted: true, game: friendGame('X........', { currentTurn: Marker.O, version: 1 }) }, game.id);
    expect(status()).toContain('Calm Heron\'s turn');

    await play(1, 1, { accepted: true, game: friendGame('X...O....', { version: 2 }) }, game.id);
    expect(status()).toContain('Swift Otter\'s turn');
  });

  it('PL-10 in a bot game the board waits for the bot\'s push and then the turn is the human\'s again', async () => {
    const game = botGame();
    await openGame(game);

    await play(1, 1, { accepted: true, game: botGame('....X....', { currentTurn: Marker.O, isBotTurn: true, version: 1 }) }, game.id);
    expect(status()).toBe('Unit Kestrel is thinking…');
    expect(cells().every((c) => !playable(c))).toBe(true);

    hub.push({ game: botGame('O...X....', { version: 2 }), usedFallback: false });
    await settle();

    expect(status()).toBe('Your turn');
    expect(cell(0, 0).getAttribute('aria-label')).toBe('Row 1, column 1, O');
    expect(playable(cell(0, 1))).toBe(true);
  });

  it('PL-11 an occupied cell, a finished game and the bot\'s turn are not playable: aria-disabled, never disabled, and clicks do nothing', async () => {
    const game = friendGame('X........', { currentTurn: Marker.O });
    await openGame(game);
    expect(playable(cell(0, 0))).toBe(false);
    expect(cell(0, 0).hasAttribute('disabled')).toBe(false);
    expect(cell(0, 0).getAttribute('aria-disabled')).toBe('true');
    expect(playable(cell(2, 2))).toBe(true);

    cell(0, 0).click();
    await settle();
    http.expectNone(post(game, 'moves'));
  });

  it('PL-11 nothing is playable once the game is won', async () => {
    const game = friendGame('XXXOO....', { status: GameStatus.Won, winnerId: 'p-x', winningCells: [0, 1, 2] });
    await openGame(game);

    expect(cells().every((c) => !playable(c))).toBe(true);
    cell(2, 2).click();
    await settle();
    http.expectNone(post(game, 'moves'));
  });

  it('PL-11 nothing is playable on the bot\'s turn', async () => {
    const game = botGame('X........', { currentTurn: Marker.O, isBotTurn: true });
    await openGame(game);
    http.expectOne(post(game, 'bot-turn')).flush(new Blob([]), { status: 202, statusText: 'Accepted' });
    await settle();

    expect(cells().every((c) => !playable(c))).toBe(true);
    cell(2, 2).click();
    await settle();
    http.expectNone(post(game, 'moves'));
  });

  // ---- PL-12 – PL-14: rejections and pushes ------------------------------------------------------------------------

  it('PL-12 a rejected move says so in plain words, never why, and refreshes the board from the answer', async () => {
    const game = friendGame();
    await openGame(game);

    await play(
      2,
      2,
      { accepted: false, rejection: 'CellOccupied', game: friendGame('....O...X', { currentTurn: Marker.O, version: 3 }) },
      game.id,
    );

    expect(text()).toContain('That move isn\'t possible. Try another cell.');
    noTechnicalWords(text());
    expect(cell(1, 1).getAttribute('aria-label')).toBe('Row 2, column 2, O');
  });

  it('PL-12 the rejection message goes away on the next successful move', async () => {
    const game = friendGame();
    await openGame(game);
    await play(0, 0, { accepted: false, rejection: 'NotYourTurn', game: friendGame('.X.......', { currentTurn: Marker.X, version: 2 }) }, game.id);
    expect(text()).toContain('That move isn\'t possible');

    await play(2, 2, { accepted: true, game: friendGame('.X......X', { currentTurn: Marker.O, version: 3 }) }, game.id);

    expect(text()).not.toContain('That move isn\'t possible');
  });

  it('PL-13 a pushed game with a lower version is ignored and a newer one replaces the board', async () => {
    const game = friendGame('X........', { currentTurn: Marker.O, version: 4 });
    await openGame(game);

    hub.push({ game: friendGame('.........', { version: 2 }), usedFallback: false });
    await settle();
    expect(cell(0, 0).getAttribute('aria-label')).toBe('Row 1, column 1, X');

    hub.push({ game: friendGame('XO.......', { version: 5 }), usedFallback: false });
    await settle();
    expect(cell(0, 1).getAttribute('aria-label')).toBe('Row 1, column 2, O');
  });

  it('PL-13 a push for a different game is ignored', async () => {
    const game = friendGame('X........', { currentTurn: Marker.O, version: 1 });
    await openGame(game);

    hub.push({ game: friendGame('XOOOO....', { id: 'another-game', version: 9 }), usedFallback: false });
    await settle();

    expect(names().filter((n) => n.endsWith(', O'))).toHaveLength(0);
  });

  it('PL-14 a fallback move shows a small note until the next human move, never saying why', async () => {
    const game = botGame();
    await openGame(game);
    await play(1, 1, { accepted: true, game: botGame('....X....', { currentTurn: Marker.O, isBotTurn: true, version: 1 }) }, game.id);

    hub.push({ game: botGame('O...X....', { version: 2 }), usedFallback: true });
    await settle();
    expect(text()).toContain('The bot made a quick move this turn.');
    noTechnicalWords(text());

    await play(2, 2, { accepted: true, game: botGame('O...X...X', { currentTurn: Marker.O, isBotTurn: true, version: 3 }) }, game.id);
    expect(text()).not.toContain('The bot made a quick move this turn.');
  });

  it('PL-14 no note when the bot did not need its fallback', async () => {
    const game = botGame();
    await openGame(game);
    await play(1, 1, { accepted: true, game: botGame('....X....', { currentTurn: Marker.O, isBotTurn: true, version: 1 }) }, game.id);

    hub.push({ game: botGame('O...X....', { version: 2 }), usedFallback: false });
    await settle();

    expect(text()).not.toContain('quick move');
  });

  // ---- PL-15 – PL-17: winning, restarting, new game ---------------------------------------------------------------

  it('PL-15 highlights exactly the cells the Api names as winning', async () => {
    await openGame(friendGame('XXXOO....', { status: GameStatus.Won, winnerId: 'p-x', winningCells: [0, 1, 2] }));

    expect(highlighted()).toEqual([0, 1, 2]);
  });

  it('PL-15 highlights every cell of a double win', async () => {
    await openGame(friendGame('XXXXOOX.O', { status: GameStatus.Won, winnerId: 'p-x', winningCells: [0, 1, 2, 3, 6] }));

    expect(highlighted()).toEqual([0, 1, 2, 3, 6]);
  });

  it('PL-15 never works out a line itself: nothing is highlighted when the Api names no cells', async () => {
    await openGame(friendGame('XXXOO....', { status: GameStatus.Won, winnerId: 'p-x', winningCells: undefined }));

    expect(highlighted()).toEqual([]);
  });

  it('PL-15 nothing is highlighted in a game in progress or a draw', async () => {
    await openGame(friendGame('XOXXOOOXX', { status: GameStatus.Draw }));

    expect(highlighted()).toEqual([]);
  });

  it('PL-16 Restart asks first, and sends nothing until the player confirms', async () => {
    const game = friendGame('X...O....', { version: 2 });
    await openGame(game);

    button('Restart')?.click();
    await settle();

    expect(text()).toContain('Restart this game?');
    expect(button('Keep playing')).toBeDefined();
    http.expectNone(post(game, 'restart'));
  });

  it('PL-16 confirming restarts: empty board, X to move, messages gone', async () => {
    const game = friendGame('X...O....', { version: 2 });
    await openGame(game);
    button('Restart')?.click();
    await settle();

    button('Restart')?.click(); // the confirming button
    await settle();
    http.expectOne(post(game, 'restart')).flush(json(friendGame('.........', { version: 3 })));
    await settle();

    expect(names().every((n) => n.endsWith(', empty'))).toBe(true);
    expect(status()).toContain('Swift Otter\'s turn');
    expect(text()).not.toContain('Restart this game?');
  });

  it('PL-16 "Keep playing" changes nothing and gives focus back to Restart', async () => {
    const game = friendGame('X...O....', { version: 2 });
    await openGame(game);
    button('Restart')?.click();
    await settle();
    expect(document.activeElement).toBe(button('Keep playing'));

    button('Keep playing')?.click();
    await settle();

    expect(text()).not.toContain('Restart this game?');
    http.expectNone(post(game, 'restart'));
    expect(document.activeElement).toBe(button('Restart'));
    expect(cell(0, 0).getAttribute('aria-label')).toBe('Row 1, column 1, X');
  });

  it('PL-16 Escape keeps playing', async () => {
    const game = friendGame('X...O....', { version: 2 });
    await openGame(game);
    button('Restart')?.click();
    await settle();

    document.activeElement?.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    await settle();

    expect(text()).not.toContain('Restart this game?');
    http.expectNone(post(game, 'restart'));
  });

  it.each([
    ['nothing has been played yet', friendGame()],
    ['the game is over', friendGame('XXXOO....', { status: GameStatus.Won, winnerId: 'p-x', winningCells: [0, 1, 2] })],
  ])('PL-16 Restart acts at once, without asking, when %s', async (_when, game) => {
    await openGame(game);

    button('Restart')?.click();
    await settle();

    expect(text()).not.toContain('Restart this game?');
    http.expectOne(post(game, 'restart')).flush(json(friendGame('.........', { version: 9 })));
    await settle();
    expect(names().every((n) => n.endsWith(', empty'))).toBe(true);
  });

  it('PL-16 after a restart in a bot game it is the human\'s turn and the fallback note is gone', async () => {
    const game = botGame('X...O....', { version: 2 });
    await openGame(game);
    hub.push({ game: botGame('X...O....', { version: 3 }), usedFallback: true });
    await settle();
    expect(text()).toContain('quick move');

    button('Restart')?.click();
    await settle();
    button('Restart')?.click();
    await settle();
    http.expectOne(post(game, 'restart')).flush(json(botGame('.........', { version: 4 })));
    await settle();

    expect(status()).toBe('Your turn');
    expect(text()).not.toContain('quick move');
  });

  it('PL-17 offers a "New game" link to the start screen', async () => {
    await openGame(friendGame());

    const link = [...page().querySelectorAll('a')].find((a) => (a.textContent ?? '').trim() === 'New game');
    expect(link?.getAttribute('href')).toBe('/');
  });

  // ---- PL-18: keyboard ---------------------------------------------------------------------------------------------

  it('PL-18 focus stays on the cell that was just played', async () => {
    const game = friendGame();
    await openGame(game);
    const played = cell(1, 1);
    played.focus();

    await play(1, 1, { accepted: true, game: friendGame('....X....', { currentTurn: Marker.O, version: 1 }) }, game.id);

    expect(document.activeElement).toBe(cell(1, 1));
    expect(document.activeElement?.getAttribute('aria-label')).toBe('Row 2, column 2, X');
  });
});
