import { ChangeDetectionStrategy, Component, DestroyRef, Injector, afterNextRender, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { ApiClient, GameDto, GameMode, GameStatus, Marker, PlayerDto, PlayerKind } from '../api/generated/api';
import { GameHub, GameUpdate } from './game-hub';
import { reconnectDelayMs } from './reconnect-delay';

/** What the player is told when something went wrong (GameErrors.md). Plain words only: never why. */
type Notice = 'rejected' | 'moveFailed' | 'restartFailed' | 'botUnavailable' | 'botUnreachable';

const NOTICE_TEXT: Record<Notice, string> = {
  rejected: "That move isn't possible. Try another cell.",
  moveFailed: "Couldn't send your move. Try again.",
  restartFailed: "Couldn't restart the game. Try again.",
  botUnavailable: 'The bot is not available right now. You can start a new game with another opponent.',
  botUnreachable: "Can't reach the bot right now. Try again.",
};

const BOT_NOTICES: Notice[] = ['botUnavailable', 'botUnreachable'];

/** The HTTP status of a failed Api call (0 when the network failed), if the error has one. */
function statusOf(error: unknown): number | undefined {
  if (typeof error === 'object' && error !== null && 'status' in error && typeof error.status === 'number') return error.status;
  return undefined;
}

/** The game at /game/{id} (PlayingScreen.md). Shows what the Api and the push channel say; decides no game rules. */
@Component({
  selector: 'app-game-screen',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink],
  templateUrl: './game-screen.html',
  styleUrl: './game-screen.css',
})
export class GameScreen {
  private readonly api = inject(ApiClient);
  private readonly hub = inject(GameHub);
  private readonly injector = inject(Injector);
  private readonly id = inject(ActivatedRoute).snapshot.paramMap.get('id') ?? '';

  protected readonly game = signal<GameDto | undefined>(undefined);
  protected readonly loadState = signal<'loading' | 'ready' | 'notFound' | 'cannotLoad'>('loading');
  private readonly sending = signal(false);
  protected readonly notice = signal<Notice | undefined>(undefined);
  protected readonly usedFallback = signal(false);
  protected readonly confirmingRestart = signal(false);
  protected readonly reconnecting = signal(false);
  private left = false;
  private droppedWhileRecovering = false;

  protected readonly players = computed<{ player: PlayerDto; current: boolean }[]>(() => {
    const game = this.game();
    if (!game) return [];
    const inProgress = game.status === GameStatus.InProgress;
    return [game.playerX, game.playerO].map((player) => ({ player, current: inProgress && player.marker === game.currentTurn }));
  });

  protected readonly noticeText = computed(() => {
    const notice = this.notice();
    return notice ? NOTICE_TEXT[notice] : '';
  });

  protected readonly statusText = computed(() => {
    const game = this.game();
    if (!game) return 'Loading game…';
    const bot = [game.playerX, game.playerO].find((p) => p.kind === PlayerKind.Bot);
    const againstBot = game.mode === GameMode.VsBot && bot !== undefined;
    switch (game.status) {
      case GameStatus.Draw:
        return "It's a draw.";
      case GameStatus.Won: {
        const winner = [game.playerX, game.playerO].find((p) => p.id === game.winnerId);
        if (againstBot) return winner === bot ? `${bot.displayName} wins.` : 'You win!';
        return `${winner?.displayName ?? ''} wins!`;
      }
      default: {
        if (againstBot) return game.isBotTurn ? `${bot.displayName} is thinking…` : 'Your turn';
        const mover = game.currentTurn === Marker.X ? game.playerX : game.playerO;
        return `${mover.displayName}'s turn`;
      }
    }
  });

  private readonly canPlay = computed(() => {
    const game = this.game();
    return !!game && !this.sending() && game.status === GameStatus.InProgress && !game.isBotTurn;
  });

  constructor() {
    this.hub.updates.pipe(takeUntilDestroyed()).subscribe((update) => this.onPush(update));
    this.hub.dropped.pipe(takeUntilDestroyed()).subscribe(() => void this.onConnectionLost());
    void this.open();

    inject(DestroyRef).onDestroy(() => {
      this.left = true;
      void this.hub.leave(this.id).then(() => this.hub.close());
    });
  }

  /** Connect, join the game's group, then load the game; resume the bot's turn if it is the bot's (PL-2, GE-2). */
  protected async open(): Promise<void> {
    this.loadState.set('loading');
    let game: GameDto;
    try {
      await this.hub.connect();
      await this.hub.join(this.id);
      if (this.left) return;
      game = await firstValueFrom(this.api.getGame(this.id));
    } catch (error) {
      if (!this.left) this.loadState.set(statusOf(error) === 404 ? 'notFound' : 'cannotLoad');
      return;
    }
    this.show(game);
    this.loadState.set('ready');
    if (game.isBotTurn) await this.resumeBot();
  }

  /** The connection was lost while the game was open: try again until it works, then catch up (GameReconnect.md). */
  private async onConnectionLost(): Promise<void> {
    if (this.loadState() !== 'ready') return;
    if (this.reconnecting()) {
      this.droppedWhileRecovering = true;
      return;
    }
    this.reconnecting.set(true);
    for (let attempt = 1; !this.left; attempt++) {
      await new Promise<void>((resolve) => setTimeout(resolve, reconnectDelayMs(attempt)));
      if (this.left) return;
      try {
        this.droppedWhileRecovering = false;
        await this.hub.connect();
        await this.hub.join(this.id);
        if (this.left) return;
        const game = await firstValueFrom(this.api.getGame(this.id));
        if (this.left) return;
        if (this.droppedWhileRecovering) continue; // lost again before we were done: start over
        this.show(game);
        this.reconnecting.set(false);
        if (game.isBotTurn) await this.resumeBot();
        return;
      } catch (error) {
        if (statusOf(error) === 404) {
          this.reconnecting.set(false);
          this.gameGone();
          return;
        }
      }
    }
  }

  /** Asks the Api to play the bot's turn again; its move arrives by push (GE-3). */
  protected async resumeBot(): Promise<void> {
    this.notice.set(undefined);
    try {
      await firstValueFrom(this.api.resumeBotTurn(this.id));
    } catch (error) {
      this.notice.set(statusOf(error) === 503 ? 'botUnavailable' : 'botUnreachable');
    }
  }

  /** Shows a game unless the screen already shows a newer one (PL-13). */
  private show(game: GameDto): void {
    const current = this.game();
    if (current && game.version < current.version) return;
    this.game.set(game);
  }

  private onPush(update: GameUpdate): void {
    if (update.game.id !== this.id) return;
    const before = this.game();
    this.show(update.game);
    if (this.game() === before) return;
    this.usedFallback.set(update.usedFallback);
    if (BOT_NOTICES.includes(this.notice() as Notice)) this.notice.set(undefined);
  }

  // ---- the board ----

  protected cellLabel(index: number): string {
    const marker = this.game()?.cells[index];
    const what = marker === Marker.X ? 'X' : marker === Marker.O ? 'O' : 'empty';
    return `Row ${Math.floor(index / 3) + 1}, column ${(index % 3) + 1}, ${what}`;
  }

  protected isPlayable(index: number): boolean {
    return this.canPlay() && this.game()?.cells[index] === Marker.None;
  }

  protected isWinning(index: number): boolean {
    return this.game()?.winningCells?.includes(index) ?? false;
  }

  protected play(index: number): void {
    if (!this.isPlayable(index)) return;
    this.sending.set(true);
    this.notice.set(undefined);
    this.usedFallback.set(false);
    this.api.makeMove(this.id, { row: Math.floor(index / 3), col: index % 3 }).subscribe({
      next: (answer) => {
        this.show(answer.game);
        this.notice.set(answer.accepted ? undefined : 'rejected');
        this.sending.set(false);
      },
      error: (error: unknown) => this.moveFailed(error),
    });
  }

  /** A move could not be played: the game is gone (404), changed under us (409: look again), or it just failed. */
  private moveFailed(error: unknown): void {
    const status = statusOf(error);
    if (status === 404) return this.gameGone();
    if (status !== 409) return this.unlockWith('moveFailed');
    this.api.getGame(this.id).subscribe({
      next: (game) => {
        this.show(game);
        this.unlockWith('rejected');
      },
      error: () => this.unlockWith('moveFailed'),
    });
  }

  private unlockWith(notice: Notice): void {
    this.notice.set(notice);
    this.sending.set(false);
  }

  private gameGone(): void {
    this.sending.set(false);
    this.confirmingRestart.set(false);
    this.loadState.set('notFound');
  }

  // ---- restarting ----

  protected restart(): void {
    const game = this.game();
    const nothingToLose = !game || game.status !== GameStatus.InProgress || game.cells.every((c) => c === Marker.None);
    if (nothingToLose) this.confirmRestart();
    else {
      this.confirmingRestart.set(true);
      this.focusAfterRender('.keep-playing');
    }
  }

  protected keepPlaying(): void {
    this.confirmingRestart.set(false);
    this.focusAfterRender('.restart');
  }

  protected confirmRestart(): void {
    this.confirmingRestart.set(false);
    this.notice.set(undefined);
    this.usedFallback.set(false);
    this.api.restartGame(this.id).subscribe({
      next: (game) => this.show(game),
      error: (error: unknown) => (statusOf(error) === 404 ? this.gameGone() : this.notice.set('restartFailed')),
    });
  }

  private focusAfterRender(selector: string): void {
    afterNextRender(() => document.querySelector<HTMLElement>(selector)?.focus(), { injector: this.injector });
  }
}
