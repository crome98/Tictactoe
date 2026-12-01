# PlayBotTurn — acceptance criteria

**Status:** agreed (2026-11-29)
**Requirements:** R8, R9, R10, R11
**Input:** game ID (runs in the background, started by MakeMove or ResumeBotTurn)
**Output:** none returned; the new game state is pushed to the game's viewers
**Settings:** `Bot:MaxAttempts` (default 3), `Bot:RetryBaseDelayMs` (default 500), `Bot:RetryJitter` (default 0.2), passed in as `BotOptions`

## The bot moves

- **PB-1** When it is the bot's turn, the bot's strategy for the game's difficulty chooses a move, the move is played, the game is saved, and the new state is pushed with "fallback used" = false.
- **PB-2** If the chosen move is rejected by the rules (taken cell, off the board), the strategy is asked again and is told which moves were rejected and why. The first accepted move is played; "fallback used" = false.
- **PB-3** If the strategy fails to produce a move (timeout, outage, unreadable reply), that counts as a failed attempt, the same as a rejected move.
- **PB-4** After the maximum number of failed attempts (`Bot:MaxAttempts`, default 3), a random legal move is played, the game is saved, and the new state is pushed with "fallback used" = true. The game never gets stuck.
- **PB-5** A bot move can win the game, exactly like a human move. (A bot move can never end in a draw: the bot plays O, and X always makes the 9th move.)

## Nothing happens (no strategy call, no save, no push)

- **PB-6** When it is not the bot's turn: the human is to move, the game is over, or it is a VsFriend game. This also covers a duplicate bot turn and a bot turn started before a restart.
- **PB-7** When the game does not exist.

## Conflicts

- **PB-8** If the game changed while the bot was thinking (for example a restart), the bot's move is discarded: nothing is saved and nothing is pushed.

## Waiting between attempts (exponential backoff with jitter, added 2026-11-29)

- **PB-10** After a failed attempt that may be retried, the next attempt waits `RetryBaseDelayMs × 2^(n−1)` plus a random extra of 0 to `RetryJitter` of that, where n counts the failed attempts so far in this turn. With the defaults: 500–600 ms before the 2nd attempt, 1,000–1,200 ms before the 3rd.
- **PB-11** After a rejected move, the next attempt starts at once (the strategy answered; it only chose a bad cell).
- **PB-12** After the last attempt there is no wait: the random move is played straight away.
- **PB-13** A failure the strategy marks as "do not retry" ends the attempts at once: no wait, no further attempts, and a random legal move is played with "fallback used" = true. (Follows Google's advice not to retry client errors such as 400, 401, 403; see GeminiBotStrategy GM-10.)
- **PB-14** If the turn is cancelled during a wait, it stops: nothing is saved and nothing is pushed.

## Failures

- **PB-9** An unexpected error is logged and does not crash the app. The game stays on the bot's turn, so ResumeBotTurn can start it again.
  *Tested with `BackgroundBotTurnScheduler` in Infrastructure (step 4): PlayBotTurn lets unexpected errors pass up, and the scheduler that runs it in the background logs them.*

## Notes for the tests

- Waiting goes through .NET's `TimeProvider`. Tests use a hand-written `MockTimeProvider` that records each requested delay and completes it at once, so they check the delays asked for without real waiting. Jitter is random, so tests check that each delay lies in its range.
- The fallback move is random. Tests check that the cell played was a legal (empty) one and that "fallback used" is true, not which cell.
