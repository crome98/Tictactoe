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
  private readonly drops = new Subject<void>();
  readonly dropped = this.drops.asObservable();

  private gate: Promise<void> = Promise.resolve();
  private connectFails = false;

  /** Makes joining wait until the returned function is called (to check what happens before the join is done). */
  holdJoin(): () => void {
    let release!: () => void;
    this.gate = new Promise<void>((resolve) => (release = resolve));
    return release;
  }

  /** The next connect attempts fail (the push channel can't be reached) until `connectWorks()`. */
  failConnect(): void {
    this.connectFails = true;
  }

  connectWorks(): void {
    this.connectFails = false;
  }

  /** The connection that was up is lost. */
  drop(): void {
    this.drops.next();
  }

  /** How many times the screen asked for a connection. */
  get connects(): number {
    return this.calls.filter((c) => c === 'connect').length;
  }

  /** The server pushes a game to everyone who joined. */
  push(update: GameUpdate): void {
    this.pushes.next(update);
  }

  connect(): Promise<void> {
    this.calls.push('connect');
    return this.connectFails ? Promise.reject(new Error('hub unreachable: internal detail')) : Promise.resolve();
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
