# Playing screen (the game at `/game/{id}`) — acceptance criteria

**Status:** agreed and implemented (2026-12-03; decisions of 2026-12-03 applied: the Api provides the winning cells, Restart asks first, bot-game wording as proposed)
**Requirements:** R1–R5, R7 (a board, turns, win or draw, restart, VsFriend and VsBot), R11 (the human's move is answered at once; the bot's move arrives by push with a "bot is thinking" state), A3 (resume a lost bot turn), U1/U4/U6 (glass look, animation with reduced motion respected, X and O colors from the palette). The server side is already agreed: `GamesApi.md` (REST), `GameHub.md` (push). Pushes carry `{ game, usedFallback }`.
**Depends on:** `WinningLine.md` (the Api's `winningCells`; the client never works out results itself).
**Replaces:** the placeholder at `/game/{id}` from `StartScreen.md` SS-8.
**Tested in:** Vitest (the REST calls stubbed with `HttpTestingController`; the push channel replaced by a hand-written `MockGameHub`, see "How the client talks to the hub") and Playwright against the real backend (Friend games, and Hard-bot games, so Gemini is never involved). Tests look at what the player sees and does and at the requests sent; never at component state.

## How the client talks to the hub

The screen never uses the SignalR library directly. A small service `GameHub` (in the client) wraps `@microsoft/signalr` (version matching the Api's SignalR 10.x) and offers: connect, join a game, leave a game, a stream of pushed `{ game, usedFallback }`, and close. Tests replace it with a hand-written `MockGameHub` (it records joins, leaves and closes, and lets a test "push" a game). The reconnect slice later extends this same service; this slice only connects once.

## Opening a game

- **PL-1** `/game/{id}` first shows a loading state ("Loading game…", in the status region), then the game.
- **PL-2** On opening, in this order: connect to the hub, join this game's group, then load the game (`GET /api/games/{id}`). Joining first means a push can't be missed between the load and the join (`GameHub.md` recovery step 2). If the loaded game is on the bot's turn (for example after a page reload), the screen asks the Api to resume it (`POST /api/games/{id}/bot-turn`, recovery step 3), then waits for the push as usual.
- **PL-3** Leaving the screen (to the start screen or closing the tab) leaves the game's group and closes the connection.

## What the player sees

- **PL-4** The board is nine buttons in a 3×3 grid inside a group named "Board", read row by row. Each button's accessible name says where it is and what is on it: "Row 1, column 1, empty", "Row 2, column 3, X", "Row 3, column 2, O".
- **PL-5** Above the board both players are shown with their generated names and markers: "Swift Otter · X", "Calm Heron · O"; the bot is marked "Bot". The player whose turn it is is highlighted (also while the game is over: nobody).
- **PL-6** A status line (a polite live region) says what is happening, in plain words:
  - VsFriend: "{name}'s turn" · "{name} wins!" · "It's a draw."
  - VsBot, human to move: "Your turn" · human wins: "You win!" · bot wins: "{bot name} wins." · draw: "It's a draw."
  - VsBot, bot to move: "{bot name} is thinking…"
- **PL-7** X and O have their own colors from theme tokens (`--color-mark-x`, `--color-mark-o`, defined in both theme files from the palette: dark theme X ice white and O gold, light theme X deep navy and O dark gold). A mark draws in with a short animation when it appears.

## Playing

- **PL-8** Clicking an empty cell on a human's turn sends one move (`POST /api/games/{id}/moves` with the 0-based `row` and `col` of the cell). While the answer is awaited the whole board is not playable, so a double click sends one move. The board then shows the game from the answer.
- **PL-9** VsFriend: the two players take turns on the same screen; the answer to each move already shows whose turn is next.
- **PL-10** VsBot: after the human's move the status shows "{bot name} is thinking…" and the board is not playable. When the bot's move arrives by push, the board shows it and the turn is the human's again.
- **PL-11** A cell is **not playable** when it is occupied, the game is over, it is the bot's turn, or a move is being sent. A not-playable cell is marked `aria-disabled="true"` and ignores clicks. (Cells are not `disabled`, so keyboard focus is not lost after a move.)
- **PL-12** If the Api rejects a move (`accepted: false`: not your turn, cell occupied, game over, out of bounds — possible only when the screen was out of date), the player sees "That move isn't possible. Try another cell." and the board is refreshed from the game in the answer. The message goes away on the next successful move or restart. The same plain text is used for every rejection reason; the reason is never shown.
- **PL-13** A pushed game that is older than the one shown (lower `version`) is ignored; a newer one replaces it. A push for a different game is ignored.
- **PL-14** When a push says `usedFallback: true`, a small note "The bot made a quick move this turn." is shown next to the status until the next human move or restart. (It never says why.)

## Winning, drawing, restarting

- **PL-15** When a player wins, the cells named by the game's `winningCells` (every completed line) are highlighted (an accent border and a stronger background) and the board is not playable. The client only displays them: it never looks for lines itself. A game without `winningCells` (in progress, draw) highlights nothing.
- **PL-16** A **Restart** button is always available, also mid-game and after the game ended (the design allows "restart at any time"). Pressing it **asks first**, so it cannot be hit by accident: the game area shows "Restart this game?" with **Restart** and **Keep playing** (focus moves to **Keep playing**; Escape also keeps playing). Only the confirming **Restart** sends `POST /api/games/{id}/restart`; then the board is empty, X is to move, notes and messages are gone, and in a bot game it is the human's turn. **Keep playing** changes nothing and returns focus to the Restart button. Restart keeps the players and the settings. If the game is already over, or nothing has been played yet, there is nothing to lose, so Restart acts at once without asking.
- **PL-17** A **New game** link goes to the start screen (`/`).

## Look and feel

- **PL-18** Keyboard: Tab reaches the cells (row by row), then **Restart**, then **New game**; Enter or Space plays the focused cell; focus is visible and stays on the cell that was just played.
- **PL-19** In both themes the page passes the automated accessibility check (contrast included) mid-game and when the game is won (highlighted cells).
- **PL-20** With reduced motion preferred, marks appear without animation.
- **PL-21** At 390 px wide the board fits without sideways scrolling, cells are at least 44 px high, and the player names wrap instead of overflowing.

## Deliberately not required (next slices or later)

- **Errors while loading or talking to the Api** — unknown game (`404`), network or server failures, `409`: the next slice ("errors"). Until then the screen only has the happy path plus PL-12.
- **Losing and regaining the connection** (reconnect with backoff, "reconnecting…", re-join, resync): the slice after that. This slice connects once.
- Two devices, choosing X or O, move history, undo, sound.
- Arrow-key movement inside the board (Tab through the cells is enough for 9 cells).
