const FIRST_WAIT_MS = 500;
const LONGEST_WAIT_MS = 5000;
const SHORTER_BY_AT_MOST = 0.2;

/**
 * How long to wait before reconnect attempt `attempt` (counting from 1): GameReconnect.md GR-4.
 * 0.5 s, 1 s, 2 s, 4 s, then 5 s every time, each made up to 20 % shorter at random (never longer, so 5 s is a hard maximum).
 * `random` returns a number from 0 up to (not including) 1.
 */
export function reconnectDelayMs(attempt: number, random: () => number = Math.random): number {
  const plain = Math.min(LONGEST_WAIT_MS, FIRST_WAIT_MS * 2 ** (attempt - 1));
  return plain * (1 - SHORTER_BY_AT_MOST * random());
}
