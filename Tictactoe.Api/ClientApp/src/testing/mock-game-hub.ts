import { Subject } from 'rxjs';
import { GameHub, GameUpdate } from '../app/game/game-hub';

/**
 * A hand-written stand-in for the push channel (PlayingScreen.md, "How the client talks to the hub").
 * Records what the screen asks of it, and lets a test push a game as the server would.
 */
export class MockGameHub implements GameHub {
  /** In order: 'connect', 'join:<id>', 'leave:<id>', 'close'. */
  readonly calls: string[] = [];

  private readonly pushes = new Subject<GameUpdate>();
  readonly updates = this.pushes.asObservable();

  private gate: Promise<void> = Promise.resolve();

  /** Makes joining wait until the returned function is called (to check what happens before the join is done). */
  holdJoin(): () => void {
    let release!: () => void;
    this.gate = new Promise<void>((resolve) => (release = resolve));
    return release;
  }

  /** The server pushes a game to everyone who joined. */
  push(update: GameUpdate): void {
    this.pushes.next(update);
  }

  connect(): Promise<void> {
    this.calls.push('connect');
    return Promise.resolve();
  }

  async join(gameId: string): Promise<void> {
    this.calls.push(`join:${gameId}`);
    await this.gate;
  }

  leave(gameId: string): Promise<void> {
    this.calls.push(`leave:${gameId}`);
    return Promise.resolve();
  }

  close(): Promise<void> {
    this.calls.push('close');
    return Promise.resolve();
  }
}
