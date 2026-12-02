import { ChangeDetectionStrategy, Component, DestroyRef, Injector, afterNextRender, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { ApiClient, GameDto, GameMode, GameStatus, Marker, PlayerDto, PlayerKind } from '../api/generated/api';
import { GameHub, GameUpdate } from './game-hub';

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
  private readonly sending = signal(false);
  protected readonly moveRejected = signal(false);
  protected readonly usedFallback = signal(false);
  protected readonly confirmingRestart = signal(false);

  protected readonly players = computed<{ player: PlayerDto; current: boolean }[]>(() => {
    const game = this.game();
    if (!game) return [];
    const inProgress = game.status === GameStatus.InProgress;
    return [game.playerX, game.playerO].map((player) => ({ player, current: inProgress && player.marker === game.currentTurn }));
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
    this.open();

    let left = false;
    inject(DestroyRef).onDestroy(() => {
      left = true;
      void this.hub.leave(this.id).then(() => this.hub.close());
    });
    this.isLeft = () => left;
  }

  private isLeft: () => boolean = () => false;

  /** Connect, join the game's group, then load the game; resume the bot's turn if it is the bot's (PL-2). */
  private async open(): Promise<void> {
    await this.hub.connect();
    await this.hub.join(this.id);
    if (this.isLeft()) return;
    const game = await firstValueFrom(this.api.getGame(this.id));
    this.show(game);
    if (game.isBotTurn) await firstValueFrom(this.api.resumeBotTurn(this.id));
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
    if (this.game() !== before) this.usedFallback.set(update.usedFallback);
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
    this.moveRejected.set(false);
    this.usedFallback.set(false);
    this.api.makeMove(this.id, { row: Math.floor(index / 3), col: index % 3 }).subscribe({
      next: (answer) => {
        this.show(answer.game);
        this.moveRejected.set(!answer.accepted);
        this.sending.set(false);
      },
      error: () => this.sending.set(false),
    });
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
    this.moveRejected.set(false);
    this.usedFallback.set(false);
    this.api.restartGame(this.id).subscribe((game) => this.show(game));
  }

  private focusAfterRender(selector: string): void {
    afterNextRender(() => document.querySelector<HTMLElement>(selector)?.focus(), { injector: this.injector });
  }
}
