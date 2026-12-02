import { BotDto, Difficulty, GameDto, GameMode, GameStatus, Marker, PlayerKind } from '../app/api/generated/api';

/** A game as the Api returns it right after creation. Override only what a test cares about. */
export function aGame(overrides: Partial<GameDto> = {}): GameDto {
  return {
    id: '3f2b6a1e-8c4d-4e57-9a10-2b7c5d9e0f11',
    mode: GameMode.VsFriend,
    difficulty: undefined,
    playerX: { id: 'p-x', displayName: 'Swift Otter', marker: Marker.X, kind: PlayerKind.Human },
    playerO: { id: 'p-o', displayName: 'Calm Heron', marker: Marker.O, kind: PlayerKind.Human },
    cells: Array<Marker>(9).fill(Marker.None),
    currentTurn: Marker.X,
    status: GameStatus.InProgress,
    winnerId: undefined,
    winningCells: undefined,
    isBotTurn: false,
    version: 0,
    ...overrides,
  };
}

/** What GET /api/bots returns. */
export function bots(normalAvailable: boolean, hardAvailable = true): BotDto[] {
  return [
    { difficulty: Difficulty.Normal, available: normalAvailable },
    { difficulty: Difficulty.Hard, available: hardAvailable },
  ];
}
