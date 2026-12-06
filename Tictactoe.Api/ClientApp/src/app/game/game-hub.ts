import { Observable } from 'rxjs';
import { GameDto } from '../api/generated/api';

/** What the server pushes after a game changed (GameHub.md: `GameUpdated`). */
export interface GameUpdate {
  game: GameDto;
  usedFallback: boolean;
}

/**
 * The push channel as the game screen sees it (PlayingScreen.md, "How the client talks to the hub").
 * The screen never uses the SignalR library directly; tests provide a hand-written MockGameHub.
 */
export abstract class GameHub {
  /** Every game the server pushes to this connection. */
  abstract readonly updates: Observable<GameUpdate>;
  /** Emits when a connection that was up is lost (GameReconnect.md). Not for a connection attempt that fails. */
  abstract readonly dropped: Observable<void>;
  abstract connect(): Promise<void>;
  abstract join(gameId: string): Promise<void>;
  abstract leave(gameId: string): Promise<void>;
  abstract close(): Promise<void>;
}
