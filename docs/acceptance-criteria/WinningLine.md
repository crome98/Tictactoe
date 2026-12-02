# Winning line (the Api tells which cells won) — acceptance criteria

**Status:** agreed (2026-12-03; changed the same day by the user: all completed lines are reported, not just the first)
**Why:** the client only displays; it must not work out game results. `GameDto` says who won (`winnerId`) but not where, so the playing screen would have to find the three cells itself. The decision (user, 2026-12-03): the backend provides the winning cells, the client highlights them.
**Touches:** Domain (`Board`/`Game`), Application (`GameDto`), Api (JSON, OpenAPI, generated client), `GamesApi.md` (the game's shape), `GameHub.md` (pushes carry the same `GameDto`).
**Tested in:** Domain unit tests (the rule), Application unit tests (the DTO), Api functional tests (the JSON).

- **WL-1** A game that was won has **winning cells**: every cell that belongs to a line the winner completed. Usually that is one line (a board's side length in cells). A single move can complete several lines at once (for example the last cell of a row and of a column), and then all of them count, a shared cell once. There is no fixed limit on how many cells are reported: whatever the completed lines contain. A game in progress, a draw, and a restarted game have none.
- **WL-2** `GameDto` has a new field `winningCells`: the **cell indexes** (row by row, the same numbering as `cells`: `row * board size + col`) of all winning cells, each once, in ascending order, or `null` when there is no winner. Examples: X wins along the top row → `[0, 1, 2]`; the main diagonal → `[0, 4, 8]`; the anti-diagonal → `[2, 4, 6]`; X completes the top row and the left column with one move → `[0, 1, 2, 3, 6]` (examples for the standard 3×3 board).
- **WL-3** It is derived from the board and the winner, never stored: nothing changes in the saved snapshot, and a game loaded from storage reports the same line as before it was saved.
- **WL-4** Every line is reported correctly on its own (each row, each column, both diagonals), for X and for O, including a win on the last free cell (the board is full but the game is **Won**, not a draw).
- **WL-5** The field is part of every reply and push that carries a game (create, get, move answer, restart, `GameUpdated`), through the same `GameDto`. It appears in the OpenAPI document as a nullable list of integers, and the generated client is regenerated (`npm run api:generate`).
- **WL-6** Restart clears it (`null`).

## Deliberately not required

- Positions as `{row, col}` pairs: cell indexes match `cells`, which the client already reads row by row.
- Telling the client which cells form which line: the client only highlights the cells it is given, so one flat list is enough.
