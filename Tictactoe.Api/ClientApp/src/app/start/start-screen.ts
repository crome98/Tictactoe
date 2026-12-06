import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import { ApiClient, ApiException, BotDto, Difficulty, GameMode } from '../api/generated/api';

type BotsState = 'loading' | 'ready' | 'failed';
type Step = '3' | '2' | '1' | 'Go';

const COUNTDOWN: readonly Step[] = ['3', '2', '1', 'Go'];
const STEP_MS = 1000;

const CANNOT_CONNECT = "Can't connect right now. Check your connection and try again.";
const COULD_NOT_START = 'Could not start the game. Try again.';
const SERVICE_UNAVAILABLE = 503;

/**
 * The new-game panel: mode, difficulty (bot only), a 3-2-1-Go countdown and the game being created at Start.
 * Acceptance criteria: docs/acceptance-criteria/StartScreen.md and NewGameRedesign.md. The player never sees technical details (SS-9).
 */
@Component({
  selector: 'app-start-screen',
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './start-screen.html',
  styleUrl: './start-screen.css',
})
export class StartScreen {
  private readonly api = inject(ApiClient);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly modes = [
    { value: GameMode.VsFriend, label: 'Friend', text: 'Take turns on this screen.' },
    { value: GameMode.VsBot, label: 'Bot', text: 'Play with the bot.' },
  ];
  protected readonly noChoiceLine = 'Choose who you want to play against.';
  protected readonly friendLine = 'Enjoy a good time with your friend!';
  protected readonly difficulties = [Difficulty.Normal, Difficulty.Hard];
  protected readonly GameMode = GameMode;

  protected readonly mode = signal<GameMode | null>(null);
  protected readonly difficulty = signal<Difficulty | null>(null);

  private readonly botsState = signal<BotsState>('loading');
  private readonly bots = signal<readonly BotDto[]>([]);
  private readonly refused = signal<readonly Difficulty[]>([]); // bots the Api turned down since the check (503)

  protected readonly counting = signal(false);
  protected readonly step = signal<Step | null>(null);
  protected readonly steps = computed(() => (this.step() ? [this.step()] : []));
  protected readonly error = signal<string | null>(null);
  protected readonly cannotConnect = computed(() => this.botsState() === 'failed');
  protected readonly cannotConnectMessage = CANNOT_CONNECT;

  private timers: ReturnType<typeof setTimeout>[] = [];
  private createdGameId: string | null = null;
  private countdownFinished = false;

  protected readonly canStart = computed(() => {
    if (this.counting()) return false;
    const mode = this.mode();
    if (mode === GameMode.VsFriend) return true;
    const difficulty = this.difficulty();
    return mode === GameMode.VsBot && difficulty !== null && this.isAvailable(difficulty);
  });

  constructor() {
    this.loadBots();
    this.destroyRef.onDestroy(() => this.stopCountdown());
  }

  protected loadBots(): void {
    this.botsState.set('loading');
    this.api
      .getBots()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (bots) => {
          this.bots.set(bots);
          this.botsState.set('ready');
        },
        error: () => this.botsState.set('failed'),
      });
  }

  protected isAvailable(difficulty: Difficulty): boolean {
    if (this.botsState() !== 'ready' || this.refused().includes(difficulty)) return false;
    return this.bots().some((bot) => bot.difficulty === difficulty && bot.available);
  }

  /** The hint "Not available right now" is for bots we know are unavailable, not while still checking. */
  protected showUnavailableHint(difficulty: Difficulty): boolean {
    return this.botsState() === 'ready' && !this.isAvailable(difficulty);
  }

  protected chooseMode(mode: GameMode): void {
    if (this.counting() || this.mode() === mode) return; // pressing the chosen mode again changes nothing
    this.mode.set(mode);
    this.difficulty.set(null); // the difficulty belongs to the Bot choice and is forgotten when the mode changes
  }

  protected chooseDifficulty(difficulty: Difficulty): void {
    if (this.counting()) return;
    this.difficulty.set(difficulty);
  }

  protected start(): void {
    if (!this.canStart()) return; // a second press while the first is running does nothing (SS-7)
    const mode = this.mode();
    if (mode === null) return;
    const difficulty = mode === GameMode.VsBot ? this.difficulty() : null;

    this.error.set(null);
    this.counting.set(true);
    this.createdGameId = null;
    this.countdownFinished = false;
    this.runCountdown();

    this.api
      .createGame({ mode, difficulty: difficulty ?? undefined })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (game) => {
          this.createdGameId = game.id;
          this.openGameWhenReady();
        },
        error: (failure: unknown) => this.startFailed(failure, difficulty),
      });
  }

  private runCountdown(): void {
    this.stopCountdown();
    COUNTDOWN.forEach((step, index) => {
      this.timers.push(setTimeout(() => this.step.set(step), index * STEP_MS));
    });
    this.timers.push(
      setTimeout(() => {
        this.countdownFinished = true;
        this.openGameWhenReady();
      }, COUNTDOWN.length * STEP_MS),
    );
  }

  private stopCountdown(): void {
    this.timers.forEach(clearTimeout);
    this.timers = [];
  }

  /** The game opens when both the countdown is over and the game exists, whichever happens last. */
  private openGameWhenReady(): void {
    if (this.countdownFinished && this.createdGameId) {
      void this.router.navigate(['/game', this.createdGameId]);
    }
  }

  private startFailed(failure: unknown, difficulty: Difficulty | null): void {
    this.stopCountdown();
    this.step.set(null);
    this.counting.set(false);

    if (failure instanceof ApiException && failure.status === SERVICE_UNAVAILABLE && difficulty) {
      this.refused.update((list) => [...list, difficulty]);
      this.difficulty.set(null);
      this.error.set(`The ${difficulty} bot is not available right now. Pick another difficulty.`);
    } else {
      this.error.set(COULD_NOT_START);
    }
  }
}
