# ResumeBotTurn — acceptance criteria

**Status:** agreed (2026-11-28)
**Requirements:** R11 (recovery of a lost bot turn, decision A3)
**Input:** game ID
**Output:** none (the bot's move arrives by push, as usual)

- **RB-1** For a VsBot game that is in progress with the bot to move, a bot turn is started in the background.
- **RB-2** For any other game (human to move, game over, VsFriend), nothing is started. This is not an error.
- **RB-3** An unknown game ID gives a "game not found" error (API: `404`).
- **RB-4** Calling it while a bot turn is already running is safe: at most one bot move lands on the board, because PlayBotTurn discards a duplicate through the version check.
  *Tested here as "calling it twice starts two turns without error"; "at most one move lands" is covered by PlayBotTurn PB-6 and PB-8.*
- **RB-5** It never changes the game itself (same version before and after).
