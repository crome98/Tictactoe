# RestartGame — acceptance criteria

**Status:** agreed (2026-11-28)
**Requirements:** R5, R7
**Input:** game ID
**Output:** the game's state after the restart

- **RG-1** Restarting a game in progress, won or drawn gives an empty board, status in progress, X to move and no winner. The game is saved.
- **RG-2** The game keeps its ID, both players (IDs, names, markers) and its settings (mode and difficulty).
- **RG-3** In a VsBot game the human moves first after a restart, and no bot turn is started.
- **RG-4** A bot move that was being worked out before the restart never lands on the new board (it is discarded by the version check in PlayBotTurn).
- **RG-5** An unknown game ID gives a "game not found" error (API: `404`).
- **RG-6** If someone else changed the game between loading and saving, the restart is not saved and a "conflict" error is returned (API: `409`).
