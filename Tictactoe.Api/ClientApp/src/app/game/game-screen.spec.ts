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

  // ---- docs/acceptance-criteria/GameErrors.md ----------------------------------------------------------------------

  const serverError = { status: 500, statusText: 'Server Error' };
  const notFound = { status: 404, statusText: 'Not Found' };
  const conflict = { status: 409, statusText: 'Conflict' };
  const unavailable = { status: 503, statusText: 'Service Unavailable' };
  const problem = (title: string): Blob => json({ title: `internal ${title}`, detail: 'boom stack trace' });
  const failWithNetworkError = (request: TestRequest): void => request.error(new ProgressEvent('error'));

  const technical = ['404', '409', '500', '503', 'boom', 'internal', 'HttpErrorResponse', 'SignalR', 'Gemini', 'server', 'hub', 'stack'];
  const expectPlain = (shown: string): void => {
    for (const word of technical) expect(shown.toLowerCase()).not.toContain(word.toLowerCase());
  };

  const alerts = (): string => [...page().querySelectorAll('[role="alert"]')].map((a) => (a.textContent ?? '').replace(/\s+/g, ' ').trim()).join(' | ');
  const newGameLink = (): HTMLAnchorElement | undefined =>
    [...page().querySelectorAll('a')].find((a) => (a.textContent ?? '').trim() === 'New game');

  const cannotLoad = "Can't load the game right now. Check your connection and try again.";
  const notFoundText = "We couldn't find this game.";

  /** Opens /game/{id} and answers the load with a failure. */
  async function openWithFailingLoad(game: GameDto, how: 'not-found' | 'server' | 'network'): Promise<void> {
    harness = await RouterTestingHarness.create(`/game/${game.id}`);
    await settle();
    const request = http.expectOne(getUrl(game));
    if (how === 'not-found') request.flush(problem('not found'), notFound);
    else if (how === 'server') request.flush(problem('server'), serverError);
    else failWithNetworkError(request);
    await settle();
  }

  describe('opening the game (GE-1 – GE-3)', () => {
    it('GE-1 an unknown game says so plainly and offers a New game link, with no board and no Restart', async () => {
      await openWithFailingLoad(friendGame(), 'not-found');

      expect(alerts()).toContain(notFoundText);
      expect(newGameLink()?.getAttribute('href')).toBe('/');
      expect(cells()).toHaveLength(0);
      expect(button('Restart')).toBeUndefined();
      expectPlain(text());
    });

    it.each([
      ['a server error', 'server'],
      ['no network', 'network'],
    ] as const)('GE-2 %s while loading says it can\'t load, with Retry and a New game link', async (_name, how) => {
      await openWithFailingLoad(friendGame(), how);

      expect(alerts()).toContain(cannotLoad);
      expect(button('Retry')).toBeDefined();
      expect(newGameLink()).toBeDefined();
      expect(cells()).toHaveLength(0);
      expectPlain(text());
    });

    it('GE-2 a push channel that can\'t be reached says the same, and nothing is asked of the Api', async () => {
      hub.failConnect();
      const game = friendGame();
      harness = await RouterTestingHarness.create(`/game/${game.id}`);
      await settle();

      expect(alerts()).toContain(cannotLoad);
      expect(button('Retry')).toBeDefined();
      expectPlain(text());
      http.expectNone(getUrl(game));
    });

    it('GE-2 Retry repeats the whole opening, showing the loading state while it runs', async () => {
      const game = friendGame();
      await openWithFailingLoad(game, 'server');

      button('Retry')?.click();
      await settle();
      expect(status()).toBe('Loading game…');
      expect(hub.calls.filter((c) => c === 'connect')).toHaveLength(2);
      expect(hub.calls.filter((c) => c === `join:${game.id}`)).toHaveLength(2);

      http.expectOne(getUrl(game)).flush(json(game));
      await settle();

      expect(cells()).toHaveLength(9);
      expect(alerts()).toBe('');
    });

    it('GE-2 Retry that fails again shows the same message again', async () => {
      const game = friendGame();
      await openWithFailingLoad(game, 'network');

      button('Retry')?.click();
      await settle();
      failWithNetworkError(http.expectOne(getUrl(game)));
      await settle();

      expect(alerts()).toContain(cannotLoad);
      expect(button('Retry')).toBeDefined();
    });

    it('GE-2 Retry after the push channel came back opens the game', async () => {
      hub.failConnect();
      const game = friendGame();
      harness = await RouterTestingHarness.create(`/game/${game.id}`);
      await settle();
      hub.connectWorks();

      button('Retry')?.click();
      await settle();
      http.expectOne(getUrl(game)).flush(json(game));
      await settle();

      expect(cells()).toHaveLength(9);
    });

    it('GE-2 Retry also resumes the bot\'s turn when it is the bot\'s', async () => {
      const game = botGame('X........', { currentTurn: Marker.O, isBotTurn: true });
      await openWithFailingLoad(game, 'server');

      button('Retry')?.click();
      await settle();
      http.expectOne(getUrl(game)).flush(json(game));
      await settle();

      http.expectOne(post(game, 'bot-turn')).flush(new Blob([]), { status: 202, statusText: 'Accepted' });
    });

    it('GE-3 when the bot is not available the board stays, with a New game link and a working Restart', async () => {
      const game = botGame('X........', { currentTurn: Marker.O, isBotTurn: true });
      await openGame(game);

      http.expectOne(post(game, 'bot-turn')).flush(problem('bot'), unavailable);
      await settle();

      expect(alerts()).toContain('The bot is not available right now. You can start a new game with another opponent.');
      expect(cells()).toHaveLength(9);
      expect(newGameLink()?.getAttribute('href')).toBe('/');
      expect(button('Restart')).toBeDefined();
      expectPlain(text());
    });

    it('GE-3 any other failure resuming the bot says it can\'t reach the bot, and Retry sends the resume again', async () => {
      const game = botGame('X........', { currentTurn: Marker.O, isBotTurn: true });
      await openGame(game);
      http.expectOne(post(game, 'bot-turn')).flush(problem('bot'), serverError);
      await settle();

      expect(alerts()).toContain("Can't reach the bot right now. Try again.");
      expectPlain(text());

      button('Retry')?.click();
      await settle();
      http.expectOne(post(game, 'bot-turn')).flush(new Blob([]), { status: 202, statusText: 'Accepted' });
      await settle();
      expect(alerts()).toBe('');
    });

    it('GE-3 the bot message goes away when the bot\'s move arrives, or the player restarts', async () => {
      const game = botGame('X........', { currentTurn: Marker.O, isBotTurn: true, version: 1 });
      await openGame(game);
      http.expectOne(post(game, 'bot-turn')).flush(problem('bot'), serverError);
      await settle();
      expect(alerts()).toContain("Can't reach the bot right now");

      hub.push({ game: botGame('XO.......', { version: 2 }), usedFallback: false });
      await settle();

      expect(alerts()).toBe('');
    });
  });

  describe('playing (GE-4 – GE-8)', () => {
    it.each([
      ['a server error', 'server'],
      ['no network', 'network'],
    ] as const)('GE-4 %s sending a move: the board is playable as before and the player is told', async (_name, how) => {
      const game = friendGame();
      await openGame(game);

      cell(1, 1).click();
      await settle();
      const request = http.expectOne(post(game, 'moves'));
      if (how === 'server') request.flush(problem('move'), serverError);
      else failWithNetworkError(request);
      await settle();

      expect(alerts()).toContain("Couldn't send your move. Try again.");
      expectPlain(text());
      expect(cell(1, 1).getAttribute('aria-label')).toBe('Row 2, column 2, empty');
      expect(cells().every((c) => playable(c))).toBe(true);
    });

    it('GE-4 the message goes away on the next successful move', async () => {
      const game = friendGame();
      await openGame(game);
      cell(1, 1).click();
      await settle();
      http.expectOne(post(game, 'moves')).flush(problem('move'), serverError);
      await settle();
      expect(alerts()).toContain("Couldn't send your move");

      await play(1, 1, { accepted: true, game: friendGame('....X....', { currentTurn: Marker.O, version: 1 }) }, game.id);

      expect(alerts()).toBe('');
    });

    it('GE-5 a conflict refreshes the game quietly and says the move isn\'t possible', async () => {
      const game = friendGame();
      await openGame(game);

      cell(0, 0).click();
      await settle();
      http.expectOne(post(game, 'moves')).flush(problem('conflict'), conflict);
      await settle();
      http.expectOne(getUrl(game)).flush(json(friendGame('.X.......', { currentTurn: Marker.O, version: 3 })));
      await settle();

      expect(alerts()).toContain("That move isn't possible. Try another cell.");
      expect(cell(0, 1).getAttribute('aria-label')).toBe('Row 1, column 2, X');
      expect(cells().every((c) => playable(c) || (c.getAttribute('aria-label') ?? '').endsWith('X'))).toBe(true);
      expectPlain(text());
    });

    it('GE-5 if that refresh fails too, the player is told the move could not be sent', async () => {
      const game = friendGame();
      await openGame(game);
      cell(0, 0).click();
      await settle();
      http.expectOne(post(game, 'moves')).flush(problem('conflict'), conflict);
      await settle();

      http.expectOne(getUrl(game)).flush(problem('server'), serverError);
      await settle();

      expect(alerts()).toContain("Couldn't send your move. Try again.");
      expect(cells().every((c) => playable(c))).toBe(true);
    });

    it('GE-6 a failed restart leaves the game as it was, closes the confirmation and says so', async () => {
      const game = friendGame('X...O....', { version: 2 });
      await openGame(game);
      button('Restart')?.click();
      await settle();
      button('Restart')?.click(); // confirm
      await settle();

      http.expectOne(post(game, 'restart')).flush(problem('restart'), serverError);
      await settle();

      expect(alerts()).toContain("Couldn't restart the game. Try again.");
      expect(text()).not.toContain('Restart this game?');
      expect(cell(0, 0).getAttribute('aria-label')).toBe('Row 1, column 1, X');
      expectPlain(text());
    });

    it('GE-6 the restart message goes away on the next successful move', async () => {
      const game = friendGame('X...O....', { version: 2 });
      await openGame(game);
      button('Restart')?.click();
      await settle();
      button('Restart')?.click();
      await settle();
      failWithNetworkError(http.expectOne(post(game, 'restart')));
      await settle();
      expect(alerts()).toContain("Couldn't restart the game");

      await play(2, 2, { accepted: true, game: friendGame('X...O...X', { version: 3 }) }, game.id);

      expect(alerts()).toBe('');
    });

    it.each([
      ['a move', async (game: GameDto) => { cell(1, 1).click(); await settle(); http.expectOne(post(game, 'moves')).flush(problem('gone'), notFound); }],
      ['a restart', async (game: GameDto) => { button('Restart')?.click(); await settle(); http.expectOne(post(game, 'restart')).flush(problem('gone'), notFound); }],
    ])('GE-7 a 404 on %s switches to "We couldn\'t find this game."', async (_what, act) => {
      const game = friendGame();
      await openGame(game);

      await act(game);
      await settle();

      expect(alerts()).toContain(notFoundText);
      expect(cells()).toHaveLength(0);
      expect(newGameLink()?.getAttribute('href')).toBe('/');
      expectPlain(text());
    });

    it('GE-8 after a failure nothing is retried by itself and a double click still sends one request', async () => {
      const game = friendGame();
      await openGame(game);
      cell(1, 1).click();
      await settle();
      http.expectOne(post(game, 'moves')).flush(problem('move'), serverError);
      await settle();

      expect(alerts()).toContain("Couldn't send your move");
      http.expectNone(post(game, 'moves')); // nothing repeats by itself

      cell(2, 2).click();
      cell(2, 2).click();
      await settle();
      expect(http.match(post(game, 'moves'))).toHaveLength(1);
    });
  });

  // ---- docs/acceptance-criteria/GameReconnect.md --------------------------------------------------------------------

  describe('when the connection is lost and regained (GR-1 – GR-9)', () => {
    const lostNote = 'Connection lost. Reconnecting…';
    const accepted = { status: 202, statusText: 'Accepted' };

    beforeEach(() => {
      // Only timers are faked (the generated client reads replies with FileReader, which needs real macrotasks).
      vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout', 'setInterval', 'clearInterval'] });
      vi.spyOn(Math, 'random').mockReturnValue(0); // no random shortening: the waits are the plain ones of GR-4
    });

    afterEach(() => {
      vi.restoreAllMocks();
      vi.useRealTimers();
    });

    /** Lets time pass, then lets replies be read and renders. */
    async function pass(ms: number): Promise<void> {
      await vi.advanceTimersByTimeAsync(ms);
      await settle();
    }

    const noteElement = (): Element | undefined =>
      [...page().querySelectorAll('*')].find((e) => e.children.length === 0 && (e.textContent ?? '').includes(lostNote));
    const noteShown = (): boolean => text().includes(lostNote);

    /** Opens the game, then the connection drops. */
    async function openThenDrop(game: GameDto): Promise<void> {
      await openGame(game);
      hub.drop();
      await settle();
    }

    /** Answers the recovery's load. */
    async function answerRecovery(game: GameDto): Promise<void> {
      http.expectOne(getUrl(game)).flush(json(game));
      await settle();
    }

    it('GR-1 says in plain words that it is reconnecting, politely, and leaves the board as it was', async () => {
      const game = friendGame('X...O....', { version: 2 });
      await openThenDrop(game);

      expect(noteShown()).toBe(true);
      expect(noteElement()?.closest('[role="status"], [aria-live="polite"]')).not.toBeNull();
      expect(alerts()).toBe('');
      expect(names().filter((n) => n.endsWith(', X'))).toHaveLength(1);
      expect(names().filter((n) => n.endsWith(', O'))).toHaveLength(1);
      expectPlain(text());
    });

    it('GR-2 once the connection is back and the game is up to date, the note goes away and the new board shows', async () => {
      const game = botGame('X........', { currentTurn: Marker.O, isBotTurn: true, version: 1 });
      await openGame(game);
      http.expectOne(post(game, 'bot-turn')).flush(new Blob([]), accepted);
      await settle();
      hub.drop();
      await settle();
      expect(status()).toContain('thinking');

      await pass(500);
      await answerRecovery(botGame('XO.......', { version: 2 })); // the bot moved while the connection was down

      expect(noteShown()).toBe(false);
      expect(cell(0, 1).getAttribute('aria-label')).toBe('Row 1, column 2, O');
      expect(status()).toBe('Your turn');
    });

    it('GR-3 the player can still play on their own turn while reconnecting', async () => {
      const game = friendGame();
      await openThenDrop(game);

      await play(1, 1, { accepted: true, game: friendGame('....X....', { currentTurn: Marker.O, version: 1 }) }, game.id);

      expect(cell(1, 1).getAttribute('aria-label')).toBe('Row 2, column 2, X');
      expect(noteShown()).toBe(true);
    });

    it('GR-3 Restart works while reconnecting', async () => {
      const game = friendGame();
      await openThenDrop(game);

      button('Restart')?.click(); // nothing played yet: acts at once
      await settle();
      http.expectOne(post(game, 'restart')).flush(json(friendGame('.........', { version: 5 })));
      await settle();

      expect(noteShown()).toBe(true);
      expect(names().every((n) => n.endsWith(', empty'))).toBe(true);
    });

    it('GR-3 in a bot game the status says the bot is thinking after the human\'s move, until recovery finds its move', async () => {
      const game = botGame();
      await openThenDrop(game);

      await play(1, 1, { accepted: true, game: botGame('....X....', { currentTurn: Marker.O, isBotTurn: true, version: 1 }) }, game.id);
      expect(status()).toContain('Unit Kestrel is thinking…');
      expect(cells().every((c) => !playable(c))).toBe(true);

      await pass(500);
      await answerRecovery(botGame('O...X....', { version: 2 }));

      expect(status()).toBe('Your turn');
      expect(playable(cell(0, 1))).toBe(true);
    });

    it('GR-3 on the bot\'s turn nothing is playable while reconnecting', async () => {
      const game = botGame('X........', { currentTurn: Marker.O, isBotTurn: true });
      await openGame(game);
      http.expectOne(post(game, 'bot-turn')).flush(new Blob([]), accepted);
      await settle();
      hub.drop();
      await settle();

      expect(noteShown()).toBe(true);
      expect(cells().every((c) => !playable(c))).toBe(true);
    });

    it('GR-4 retries after 0.5 s, then 1, 2, 4 s, then every 5 s, and never gives up', async () => {
      const game = friendGame();
      await openGame(game);
      hub.failConnect();
      hub.drop();
      await settle();
      expect(hub.connects).toBe(1); // the one from opening

      await pass(499);
      expect(hub.connects).toBe(1);
      await pass(1);
      expect(hub.connects).toBe(2); // 0.5 s

      await pass(999);
      expect(hub.connects).toBe(2);
      await pass(1);
      expect(hub.connects).toBe(3); // + 1 s

      await pass(2000);
      expect(hub.connects).toBe(4); // + 2 s
      await pass(4000);
      expect(hub.connects).toBe(5); // + 4 s
      await pass(5000);
      expect(hub.connects).toBe(6); // + 5 s
      await pass(5000);
      expect(hub.connects).toBe(7); // + 5 s again
      await pass(5 * 60 * 1000);
      expect(hub.connects).toBeGreaterThan(7 + 50);
      expect(noteShown()).toBe(true);
    });

    it('GR-4 the wait is only ever shortened by the random part, never lengthened', async () => {
      vi.spyOn(Math, 'random').mockReturnValue(0.99); // as much shortening as possible: about 0.4 s instead of 0.5 s
      const game = friendGame();
      await openGame(game);
      hub.failConnect();
      hub.drop();
      await settle();

      await pass(399);
      expect(hub.connects).toBe(1); // never shorter than 80 % of the plain 500 ms
      await pass(21);
      expect(hub.connects).toBe(2); // a little earlier than the plain 500 ms
    });

    it('GR-4 the count starts again after a successful connection', async () => {
      const game = friendGame();
      await openGame(game);
      hub.failConnect();
      hub.drop();
      await settle();
      await pass(500); // attempt 1 fails
      await pass(1000); // attempt 2 fails
      hub.connectWorks();
      await pass(2000); // attempt 3 works
      await answerRecovery(game);
      expect(noteShown()).toBe(false);

      const before = hub.connects;
      hub.drop();
      await settle();
      await pass(499);
      expect(hub.connects).toBe(before);
      await pass(1);
      expect(hub.connects).toBe(before + 1); // starts from 0.5 s again
    });

    it('GR-5 recovers in order: join again, then load the game, then resume the bot\'s turn if it is the bot\'s', async () => {
      const game = botGame('X........', { currentTurn: Marker.O, isBotTurn: true, version: 1 });
      await openGame(game);
      http.expectOne(post(game, 'bot-turn')).flush(new Blob([]), accepted);
      await settle();
      hub.drop();
      await settle();
      const release = hub.holdJoin();

      await pass(500);
      expect(hub.calls.slice(-2)).toEqual(['connect', `join:${game.id}`]);
      http.expectNone(getUrl(game)); // not asked for until the join is done

      release();
      await settle();
      await answerRecovery(game);

      http.expectOne(post(game, 'bot-turn')).flush(new Blob([]), accepted);
    });

    it('GR-5 does not ask for a bot turn when the recovered game is on the human\'s turn', async () => {
      const game = botGame('X...O....', { version: 2 });
      await openThenDrop(game);

      await pass(500);
      await answerRecovery(game);

      http.expectNone((r) => r.url.endsWith('/bot-turn'));
    });

    it('GR-6 a failed load keeps the note and is tried again with the same delays', async () => {
      const game = friendGame();
      await openThenDrop(game);
      await pass(500);
      http.expectOne(getUrl(game)).flush(problem('server'), serverError);
      await settle();
      expect(noteShown()).toBe(true);
      expect(alerts()).toBe('');

      await pass(999);
      http.expectNone(getUrl(game));
      await pass(1); // the second wait is 1 s
      await answerRecovery(friendGame('X........', { currentTurn: Marker.O, version: 1 }));

      expect(noteShown()).toBe(false);
      expect(cell(0, 0).getAttribute('aria-label')).toBe('Row 1, column 1, X');
    });

    it('GR-6 a game that is gone switches to "We couldn\'t find this game."', async () => {
      const game = friendGame();
      await openThenDrop(game);
      await pass(500);

      http.expectOne(getUrl(game)).flush(problem('gone'), notFound);
      await settle();

      expect(alerts()).toContain(notFoundText);
      expect(cells()).toHaveLength(0);
    });

    it('GR-6 a failed bot resume after recovery is told like an opening failure', async () => {
      const game = botGame('X........', { currentTurn: Marker.O, isBotTurn: true, version: 1 });
      await openGame(game);
      http.expectOne(post(game, 'bot-turn')).flush(new Blob([]), accepted);
      await settle();
      hub.drop();
      await settle();
      await pass(500);
      await answerRecovery(game);

      http.expectOne(post(game, 'bot-turn')).flush(problem('bot'), unavailable);
      await settle();

      expect(alerts()).toContain('The bot is not available right now. You can start a new game with another opponent.');
      expectPlain(text());
    });

    it('GR-7 a game that is older than the one already shown never replaces it', async () => {
      const game = friendGame('X........', { currentTurn: Marker.O, version: 4 });
      await openThenDrop(game);
      await pass(500);
      hub.push({ game: friendGame('XO.......', { version: 5 }), usedFallback: false }); // arrives before the load's answer
      await settle();

      await answerRecovery(friendGame('X........', { currentTurn: Marker.O, version: 4 }));

      expect(cell(0, 1).getAttribute('aria-label')).toBe('Row 1, column 2, O');
    });

    it('GR-8 leaving the screen stops the attempts', async () => {
      const game = friendGame();
      await openGame(game);
      hub.failConnect();
      hub.drop();
      await settle();
      await pass(500);
      const before = hub.connects;
      expect(before).toBe(2); // an attempt was made, so the test below means something

      await harness.navigateByUrl('/');
      await settle();
      await pass(60_000);

      expect(hub.connects).toBe(before);
      http.match((r) => r.url !== '/api/bots'); // the start screen asks for the bots; not under test here
    });

    it('GR-8 a recovery under way when the player leaves sends nothing more and shows nothing', async () => {
      const game = friendGame();
      await openThenDrop(game);
      const release = hub.holdJoin();
      await pass(500); // connected, join is still pending
      expect(hub.calls.filter((c) => c === `join:${game.id}`)).toHaveLength(2); // the recovery is under way

      await harness.navigateByUrl('/');
      await settle();
      release();
      await settle();

      http.expectNone(getUrl(game));
      expect(text()).not.toContain(lostNote);
    });

    it('GR-9 a first connection that fails when opening is not retried by itself (the manual Retry of GE-2 applies)', async () => {
      hub.failConnect();
      const game = friendGame();
      harness = await RouterTestingHarness.create(`/game/${game.id}`);
      await settle();
      expect(alerts()).toContain(cannotLoad);

      await pass(60_000);

      expect(hub.connects).toBe(1);
      expect(alerts()).toContain(cannotLoad);
      expect(button('Retry')).toBeDefined();
    });
  });
});
