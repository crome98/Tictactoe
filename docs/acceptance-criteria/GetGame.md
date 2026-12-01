# GetGame — acceptance criteria

**Status:** agreed (2026-11-28)
**Requirements:** R3, R6, R11
**Input:** game ID
**Output:** the game's current state

- **GG-1** For an existing game, returns its current state: ID, mode, difficulty, both players (ID, name, marker, human or bot), the board, whose turn it is, the status, the winner (if any) and the version.
- **GG-2** The state says whether it is **the bot's turn**: true only for a VsBot game that is in progress with O to move. The UI uses this to show "bot is thinking" and, after a reload, to resume a lost bot turn.
- **GG-3** For an unknown game ID, returns a "game not found" error (API: `404`).
- **GG-4** Reading a game never changes it (same version before and after).
