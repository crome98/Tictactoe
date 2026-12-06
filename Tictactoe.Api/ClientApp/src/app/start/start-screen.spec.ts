import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, TestRequest, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { aGame, bots } from '../../testing/games';
import { Difficulty, GameMode } from '../api/generated/api';
import { MockGameHub } from '../../testing/mock-game-hub';
import { routes } from '../app.routes';
import { GameHub } from '../game/game-hub';

// docs/acceptance-criteria/StartScreen.md (SS-1 – SS-9): what the player sees and does, and the requests that go out.
describe('Start screen', () => {
  let http: HttpTestingController;
  let harness: RouterTestingHarness;

  beforeEach(() => {
    // Only the countdown's timers are faked: the generated client reads replies with FileReader, which needs real macrotasks.
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout', 'setInterval', 'clearInterval'] });
    TestBed.configureTestingModule({ providers: [provideRouter(routes), provideHttpClient(), provideHttpClientTesting(), { provide: GameHub, useValue: new MockGameHub() }],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  /** The generated client reads replies as blobs and sends request bodies as JSON text. */
  const json = (value: unknown): Blob => new Blob([JSON.stringify(value)], { type: 'application/json' });
  const created = { status: 201, statusText: 'Created' }; // what the real Api answers to a create
  const bodyOf = (request: TestRequest): unknown => JSON.parse(String(request.request.body));

  // ---- what a player can see and do -------------------------------------------------------------------------------

  const page = (): HTMLElement => harness.routeNativeElement as HTMLElement;
  const text = (): string => (page().textContent ?? '').replace(/\s+/g, ' ').trim();

  const realMacrotask = (): Promise<void> =>
    new Promise((resolve) => {
      const channel = new MessageChannel();
      channel.port1.onmessage = () => {
        channel.port1.close();
        resolve();
      };
      channel.port2.postMessage(null);
    });

  /** Lets time pass (fake clock), lets replies be read (real macrotasks), then renders. */
  async function settle(ms = 0): Promise<void> {
    await vi.advanceTimersByTimeAsync(ms);
    for (let i = 0; i < 4; i++) await realMacrotask();
    harness.detectChanges();
    await harness.fixture.whenStable();
  }

  /** Opens "/" and answers the availability check. */
  async function openStartScreen(botsReply: ReturnType<typeof bots> | 'fail' | 'pending' = bots(true)): Promise<void> {
    harness = await RouterTestingHarness.create('/');
    await settle();
    if (botsReply === 'pending') return;
    const request = http.expectOne('/api/bots');
    if (botsReply === 'fail') request.flush(json({ title: 'boom' }), { status: 500, statusText: 'Server Error' });
    else request.flush(json(botsReply));
    await settle();
  }

  const group = (legend: string): HTMLFieldSetElement | undefined =>
    [...page().querySelectorAll('fieldset')].find((f) => f.querySelector('legend')?.textContent?.trim() === legend);

  /** The mode cards and the difficulty options are buttons (NG-1, NG-2). */
  function option(legend: string, label: string): HTMLButtonElement | undefined {
    return [...(group(legend)?.querySelectorAll('button') ?? [])].find((el) => (el.textContent ?? '').trim().startsWith(label));
  }
  const modeButton = (label: string): HTMLButtonElement | undefined => option('Mode', label);
  const pressed = (el: HTMLElement | undefined): boolean => el?.getAttribute('aria-pressed') === 'true';
  const isChosen = (label: string): boolean => pressed(modeButton(label));

  async function choose(legend: string, label: string): Promise<void> {
    option(legend, label)?.click();
    await settle();
  }

  const button = (name: string): HTMLButtonElement | undefined =>
    [...page().querySelectorAll('button')].find((b) => (b.textContent ?? '').trim() === name);

  const start = (): HTMLButtonElement | undefined => button('Start');

  async function pressStart(): Promise<void> {
    start()?.click();
    await settle();
  }

  /** The countdown as announced to the player (the status region), '' when nothing is announced. */
  const countdown = (): string => (page().querySelector('[role="status"]')?.textContent ?? '').trim();

  const createRequests = (): TestRequest[] => http.match((r) => r.method === 'POST' && r.url === '/api/games');

  function expectOneCreate(): TestRequest {
    return http.expectOne((r) => r.method === 'POST' && r.url === '/api/games');
  }

  const noTechnicalWords = (shown: string): void => {
    for (const word of ['Gemini', 'API', 'key', '503', '500', 'status', 'HttpErrorResponse', 'localhost', 'boom', 'problem']) {
      expect(shown.toLowerCase()).not.toContain(word.toLowerCase());
    }
  };

  // ---- SS-1, SS-2: the choices ----------------------------------------------------------------------------------

  it('SS-1 asks for the mode first, with nothing chosen and Start disabled', async () => {
    await openStartScreen();

    expect(modeButton('Friend')).toBeDefined();
    expect(modeButton('Bot')).toBeDefined();
    expect(modeButton('Friend')?.getAttribute('aria-pressed')).toBe('false');
    expect(modeButton('Bot')?.getAttribute('aria-pressed')).toBe('false');
    expect(start()?.disabled).toBe(true);
  });

  it('SS-2 shows the difficulty only after choosing Bot', async () => {
    await openStartScreen();
    expect(group('Difficulty')).toBeUndefined();

    await choose('Mode', 'Bot');

    expect(option('Difficulty', 'Normal')?.type).toBe('button');
    expect(option('Difficulty', 'Hard')?.type).toBe('button');
  });

  it('SS-2 choosing Friend again hides the difficulty and forgets the choice', async () => {
    await openStartScreen();
    await choose('Mode', 'Bot');
    await choose('Difficulty', 'Hard');

    await choose('Mode', 'Friend');
    expect(group('Difficulty')).toBeUndefined();

    await choose('Mode', 'Bot');
    expect(pressed(option('Difficulty', 'Hard'))).toBe(false);
    expect(pressed(option('Difficulty', 'Normal'))).toBe(false);
    expect(start()?.disabled).toBe(true);
  });

  // ---- SS-3, SS-4: which bots are available -----------------------------------------------------------------------

  it('SS-3 asks which bots are available once, and lets the player pick what is available', async () => {
    await openStartScreen(bots(true, true));
    await choose('Mode', 'Bot');
    await choose('Mode', 'Friend');
    await choose('Mode', 'Bot');

    http.expectNone('/api/bots');
    expect(option('Difficulty', 'Normal')?.disabled).toBe(false);
    expect(option('Difficulty', 'Hard')?.disabled).toBe(false);
  });

  it('SS-3 shows an unavailable Normal bot disabled with a plain hint and never says why', async () => {
    await openStartScreen(bots(false, true));

    await choose('Mode', 'Bot');

    expect(option('Difficulty', 'Normal')?.disabled).toBe(true);
    expect(option('Difficulty', 'Hard')?.disabled).toBe(false);
    expect(group('Difficulty')?.textContent).toContain('Not available right now');
    noTechnicalWords(text());
  });

  it('SS-3 keeps the bot difficulties disabled until the availability answer arrives', async () => {
    await openStartScreen('pending');

    await choose('Mode', 'Bot');
    expect(option('Difficulty', 'Normal')?.disabled).toBe(true);
    expect(option('Difficulty', 'Hard')?.disabled).toBe(true);

    http.expectOne('/api/bots').flush(json(bots(true)));
    await settle();
    expect(option('Difficulty', 'Normal')?.disabled).toBe(false);
    expect(option('Difficulty', 'Hard')?.disabled).toBe(false);
  });

  it('SS-4 when the availability check fails it says so plainly, offers Retry and still allows a Friend game', async () => {
    await openStartScreen('fail');

    expect(text()).toContain("Can't connect right now. Check your connection and try again.");
    noTechnicalWords(text());
    await choose('Mode', 'Bot');
    expect(option('Difficulty', 'Normal')?.disabled).toBe(true);
    expect(option('Difficulty', 'Hard')?.disabled).toBe(true);
    await choose('Mode', 'Friend');
    expect(start()?.disabled).toBe(false);
  });

  it('SS-4 Retry asks again and a good answer clears the message and enables the bots', async () => {
    await openStartScreen('fail');

    button('Retry')?.click();
    await settle();
    http.expectOne('/api/bots').flush(json(bots(true)));
    await settle();

    expect(text()).not.toContain("Can't connect right now");
    expect(button('Retry')).toBeUndefined();
    await choose('Mode', 'Bot');
    expect(option('Difficulty', 'Hard')?.disabled).toBe(false);
  });

  // ---- SS-5: when Start is possible -------------------------------------------------------------------------------

  it('SS-5 Start is enabled for Friend', async () => {
    await openStartScreen();

    await choose('Mode', 'Friend');

    expect(start()?.disabled).toBe(false);
  });

  it('SS-5 Start needs a difficulty for Bot', async () => {
    await openStartScreen();
    await choose('Mode', 'Bot');
    expect(start()?.disabled).toBe(true);

    await choose('Difficulty', 'Hard');

    expect(start()?.disabled).toBe(false);
  });

  // ---- SS-6, SS-7, SS-8: starting ---------------------------------------------------------------------------------

  it('SS-6 / NG-4 the countdown shows 3, 2, 1, Go one second apart and replaces the choices meanwhile', async () => {
    await openStartScreen();
    await choose('Mode', 'Friend');
    expect(countdown()).toBe('');

    await pressStart();
    expect(countdown()).toBe('3');
    expect(start()).toBeUndefined(); // the choices and Start are replaced by the countdown (NG-4)
    expect(group('Mode')).toBeUndefined();

    await settle(1000);
    expect(countdown()).toBe('2');
    await settle(1000);
    expect(countdown()).toBe('1');
    await settle(1000);
    expect(countdown()).toBe('Go');
    expect(start()).toBeUndefined();
    createRequests().forEach((r) => r.flush(json(aGame()), created)); // the game request was made at Start (SS-7)
  });

  it('SS-7 creates a Friend game at Start with just the mode', async () => {
    await openStartScreen();
    await choose('Mode', 'Friend');

    await pressStart();

    const request = expectOneCreate();
    expect(bodyOf(request)).toEqual({ mode: 'VsFriend' });
    request.flush(json(aGame()), created);
  });

  it('SS-7 creates a Bot game at Start with the mode and the difficulty', async () => {
    await openStartScreen();
    await choose('Mode', 'Bot');
    await choose('Difficulty', 'Hard');

    await pressStart();

    const request = expectOneCreate();
    expect(bodyOf(request)).toEqual({ mode: 'VsBot', difficulty: 'Hard' });
    request.flush(json(aGame({ mode: GameMode.VsBot, difficulty: Difficulty.Hard })), created);
  });

  it('SS-7 opens the created game after "Go", not before', async () => {
    await openStartScreen();
    await choose('Mode', 'Friend');
    await pressStart();
    expectOneCreate().flush(json(aGame({ id: 'game-123' })), created);
    await settle();

    await settle(3000); // "Go" is showing
    expect(countdown()).toBe('Go');
    expect(TestBed.inject(Router).url).toBe('/');

    await settle(1000);
    expect(TestBed.inject(Router).url).toBe('/game/game-123');
  });

  it('SS-7 when the game is created only after "Go", the game opens as soon as it arrives', async () => {
    await openStartScreen();
    await choose('Mode', 'Friend');
    await pressStart();
    const request = expectOneCreate();

    await settle(5000); // countdown finished, game not created yet
    expect(TestBed.inject(Router).url).toBe('/');

    request.flush(json(aGame({ id: 'game-late' })), created);
    await settle();

    expect(TestBed.inject(Router).url).toBe('/game/game-late');
  });

  it('SS-7 pressing Start twice creates exactly one game', async () => {
    await openStartScreen();
    await choose('Mode', 'Friend');

    start()?.click();
    start()?.click();
    await settle();

    expect(createRequests()).toHaveLength(1);
  });

  it('SS-8 the game page opens the game (the playing screen replaced the placeholder)', async () => {
    harness = await RouterTestingHarness.create('/game/abc-42');
    await settle();

    expect(text()).toContain('Loading game');
    http.expectOne('/api/games/abc-42');
  });

  // ---- docs/acceptance-criteria/NewGameRedesign.md (NG-1, NG-2, NG-4) ---------------------------------------------

  const friendLine = 'Enjoy a good time with your friend!';
  const noChoiceLine = 'Choose who you want to play against.';

  it('NG-1 the mode is two cards, each with a short description', async () => {
    await openStartScreen();

    expect(modeButton('Friend')?.type).toBe('button');
    expect(modeButton('Bot')?.type).toBe('button');
    expect(page().querySelectorAll('input[type="radio"]')).toHaveLength(0);
    expect(group('Mode')?.textContent).toContain('Take turns on this screen.');
    expect(group('Mode')?.textContent).toContain('Play with the bot.');
  });

  it('NG-1 pressing a card chooses that mode and announces it as pressed; pressing it again changes nothing', async () => {
    await openStartScreen();

    await choose('Mode', 'Bot');
    expect(modeButton('Bot')?.getAttribute('aria-pressed')).toBe('true');
    expect(modeButton('Friend')?.getAttribute('aria-pressed')).toBe('false');
    await choose('Difficulty', 'Hard');

    await choose('Mode', 'Bot'); // again
    expect(modeButton('Bot')?.getAttribute('aria-pressed')).toBe('true');
    expect(pressed(option('Difficulty', 'Hard'))).toBe(true); // nothing was forgotten

    await choose('Mode', 'Friend');
    expect(modeButton('Friend')?.getAttribute('aria-pressed')).toBe('true');
    expect(modeButton('Bot')?.getAttribute('aria-pressed')).toBe('false');
  });

  it('NG-2 before a choice the space under the cards says to choose, with no difficulty controls', async () => {
    await openStartScreen();

    expect(text()).toContain(noChoiceLine);
    expect(text()).not.toContain(friendLine);
    expect(group('Difficulty')).toBeUndefined();
  });

  it('NG-2 for Friend the space shows a friendly line and no difficulty at all', async () => {
    await openStartScreen();

    await choose('Mode', 'Friend');

    expect(text()).toContain(friendLine);
    expect(text()).not.toContain(noChoiceLine);
    expect(group('Difficulty')).toBeUndefined();
    expect(option('Difficulty', 'Normal')).toBeUndefined();
  });

  it('NG-2 for Bot the space shows the difficulty and neither friendly line', async () => {
    await openStartScreen();

    await choose('Mode', 'Bot');

    expect(option('Difficulty', 'Normal')).toBeDefined();
    expect(option('Difficulty', 'Hard')).toBeDefined();
    expect(text()).not.toContain(friendLine);
    expect(text()).not.toContain(noChoiceLine);
  });

  it('NG-2 going Bot, Hard, Friend, Bot again shows the difficulty unchosen', async () => {
    await openStartScreen();
    await choose('Mode', 'Bot');
    await choose('Difficulty', 'Hard');
    expect(pressed(option('Difficulty', 'Hard'))).toBe(true);

    await choose('Mode', 'Friend');
    expect(text()).toContain(friendLine);
    await choose('Mode', 'Bot');

    expect(pressed(option('Difficulty', 'Hard'))).toBe(false);
    expect(pressed(option('Difficulty', 'Normal'))).toBe(false);
    expect(start()?.disabled).toBe(true);
  });

  it('NG-4 when creating the game fails the choices come back as they were', async () => {
    await openStartScreen();
    await choose('Mode', 'Bot');
    await choose('Difficulty', 'Hard');
    await pressStart();
    expect(group('Mode')).toBeUndefined();

    expectOneCreate().flush(json({ title: 'boom' }), { status: 500, statusText: 'Server Error' });
    await settle();

    expect(isChosen('Bot')).toBe(true);
    expect(pressed(option('Difficulty', 'Hard'))).toBe(true);
    expect(start()?.disabled).toBe(false);
  });

  // ---- SS-9: when creating the game fails -------------------------------------------------------------------------

  it('SS-9 a 503 stops the countdown at once, explains in plain words and gives the choices back', async () => {
    await openStartScreen();
    await choose('Mode', 'Bot');
    await choose('Difficulty', 'Normal');
    await pressStart();
    expect(countdown()).toBe('3');

    expectOneCreate().flush(json({ title: 'boom' }), { status: 503, statusText: 'Service Unavailable' });
    await settle();

    expect(countdown()).toBe('');
    expect(page().querySelector('[role="alert"]')?.textContent).toContain('The Normal bot is not available right now. Pick another difficulty.');
    noTechnicalWords(page().querySelector('[role="alert"]')?.textContent ?? '');
    expect(modeButton('Friend')?.disabled).toBe(false);
    expect(option('Difficulty', 'Hard')?.disabled).toBe(false);
    expect(option('Difficulty', 'Normal')?.disabled).toBe(true); // shown disabled from now on
    expect(start()?.disabled).toBe(true); // Normal was chosen and is not available any more
  });

  it('SS-9 after a 503 the player can pick Hard and start again', async () => {
    await openStartScreen();
    await choose('Mode', 'Bot');
    await choose('Difficulty', 'Normal');
    await pressStart();
    expectOneCreate().flush(json({}), { status: 503, statusText: 'Service Unavailable' });
    await settle();

    await choose('Difficulty', 'Hard');
    expect(start()?.disabled).toBe(false);
    await pressStart();

    expect(bodyOf(expectOneCreate())).toEqual({ mode: 'VsBot', difficulty: 'Hard' });
    expect(countdown()).toBe('3');
  });

  it.each([
    ['a server error', { status: 500, statusText: 'Server Error' }],
    ['a bad request', { status: 400, statusText: 'Bad Request' }],
  ])('SS-9 %s says "Could not start the game. Try again." and lets the player try again', async (_name, failure) => {
    await openStartScreen();
    await choose('Mode', 'Friend');
    await pressStart();

    expectOneCreate().flush(json({ title: 'boom', detail: 'stack trace' }), failure);
    await settle();

    const alert = page().querySelector('[role="alert"]')?.textContent ?? '';
    expect(alert).toContain('Could not start the game. Try again.');
    noTechnicalWords(alert);
    expect(countdown()).toBe('');
    expect(start()?.disabled).toBe(false);
    await pressStart();
    expect(bodyOf(expectOneCreate())).toEqual({ mode: 'VsFriend' });
  });

  it('SS-9 having no network says the same plain thing', async () => {
    await openStartScreen();
    await choose('Mode', 'Friend');
    await pressStart();

    expectOneCreate().error(new ProgressEvent('error'));
    await settle();

    const alert = page().querySelector('[role="alert"]')?.textContent ?? '';
    expect(alert).toContain('Could not start the game. Try again.');
    noTechnicalWords(alert);
    expect(start()?.disabled).toBe(false);
  });
});
