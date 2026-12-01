# BackgroundBotTurnScheduler — acceptance criteria

**Status:** agreed (2026-11-29)
**Requirements:** R11 (human move answered at once, then "bot is thinking"), A3 (background + push), A4 (own DI scope per turn, no captive dependency), PlayBotTurn PB-9
**Implements:** `IBotTurnScheduler.Schedule(GameId id)`
**Tested in:** `Tictactoe.Infrastructure.IntegrationTests`, with a real DI container and a `MockPlayBotTurn` registered as the scoped `IUseCase<PlayBotTurnRequest>`

## Running the turn

- **BS-1** `Schedule(id)` returns at once, without waiting for the bot turn to finish (a turn that takes seconds does not delay the human's response).
- **BS-2** After `Schedule(id)`, the bot turn runs in the background for that game: `IUseCase<PlayBotTurnRequest>` is executed with that game ID.
- **BS-3** Each bot turn runs in its own new DI scope: two turns never share a scoped service, and the turn's scoped services are disposed when it ends, whether it succeeded or failed.
- **BS-4** The bot turn does not depend on the HTTP request that scheduled it: it keeps running after that request has finished and its scope is disposed.

## When the turn fails (PB-9)

- **BS-5** An exception thrown by the bot turn is caught and logged as an error that names the game ID. It never reaches the caller and never stops the app.
- **BS-6** After a failed turn, later turns still run normally.

## Deliberately not required

- No queue, retry or ordering between turns: a lost or failed turn is recovered by ResumeBotTurn (the UI calls `POST /api/games/{id}/bot-turn`).
- No waiting for running turns at shutdown: a turn cut off by shutdown is lost with the in-memory games anyway (R6).
- No limit on turns running at once: one turn per game at most matters, and PlayBotTurn's version check already discards a duplicate (PB-6, RB-4).
