# MakeMove — acceptance criteria

**Status:** agreed (2026-11-28)
**Requirements:** R1, R3, R5, R11
**Input:** game ID, row, column (the human whose turn it is makes the move; single device)
**Output:** the move result (accepted, or rejected with a reason) and the game's state

## Accepted moves

- **MM-1** A move on an empty cell by the human whose turn it is is accepted: the marker appears on the board, the turn passes, and the game is saved.
- **MM-2** A move that completes a line ends the game as **Won** with the mover as winner; a move that fills the board without a line ends it as a **Draw**. Either way the game is saved.

## Rejected moves (nothing is saved, the game is unchanged)

- **MM-3** A move on a taken cell is rejected with `CellOccupied`.
- **MM-4** A move outside the board is rejected with `OutOfBounds`.
- **MM-5** A move after the game is over is rejected with `GameOver`.
- **MM-6** In a VsBot game, a human move while it is the bot's turn is rejected with `NotYourTurn`.
- **MM-7** A rejected move is a normal result, not an error (API: `200` with the reason).

## Bot turn (VsBot)

- **MM-8** After an accepted human move in a VsBot game that is still in progress, the bot's turn is started in the background, once. The response does not wait for the bot.
- **MM-9** No bot turn is started when the move is rejected, when the move ended the game, or in a VsFriend game.

## Errors

- **MM-10** An unknown game ID gives a "game not found" error (API: `404`).
- **MM-11** If someone else changed the game between loading and saving, the move is not saved, a "conflict" error is returned (API: `409`) and no bot turn is started.
