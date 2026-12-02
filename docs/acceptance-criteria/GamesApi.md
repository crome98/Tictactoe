# Games API — HTTP contract

**Status:** agreed (2026-11-29)
**Requirements:** A1 (minimal-API endpoint group), A3 (routes, background bot turn, resume), A4, R1–R11 via the use cases
**Scope:** the Api layer only. What each use case does is already specified and tested (CreateGame, GetGame, MakeMove, RestartGame, ResumeBotTurn); this file fixes the HTTP shape around them: input validation, status codes, error mapping.
**Tested in:** `Tictactoe.Api.FunctionalTests` over real HTTP (`TestApp`). Happy paths only prove the wiring; most tests are bad input and error mapping.

## JSON conventions

- **GA-1** Property names are camelCase; enums are strings (`"VsBot"`, `"Hard"`, `"X"`, `"InProgress"`, `"CellOccupied"`); IDs are GUID strings; an empty cell is `"None"`.

## Endpoints (success)

| ID | Request | Success | Response body |
|---|---|---|---|
| **GA-2** | `POST /api/games` `{ "mode": "VsBot", "difficulty": "Hard" }` (`difficulty` omitted or `null` for VsFriend) | `201 Created`, `Location: /api/games/{id}` | the game |
| **GA-3** | `GET /api/games/{id}` | `200 OK` | the game |
| **GA-4** | `POST /api/games/{id}/moves` `{ "row": 1, "col": 1 }` | `200 OK`, **also when the move is rejected** (decided in A3) | `{ "accepted": true/false, "rejection": null or "CellOccupied"/…, "game": … }` |
| **GA-5** | `POST /api/games/{id}/restart` (no body) | `200 OK` | the game |
| **GA-6** | `POST /api/games/{id}/bot-turn` (no body) | `202 Accepted` (the bot's move, if any, arrives by push) | none |

"The game" is `GameDto`: `id`, `mode`, `difficulty`, `playerX`/`playerO` (`id`, `displayName`, `marker`, `kind`), `cells` (9 markers, row by row), `currentTurn`, `status`, `winnerId`, `winningCells` (the indexes of all winning cells, or null; see `WinningLine.md`), `isBotTurn`, `version`.

## Input validation (Api layer: shape only, never game rules)

- **GA-7** A body that is not valid JSON, or is missing where one is required → `400`.
- **GA-8** An unknown enum value (e.g. `"mode": "Banana"`, `"difficulty": "Easy"`) → `400`.
- **GA-9** A missing required field (`mode`; `row` or `col`) → `400`.
- **GA-10** `row`/`col` that are not whole numbers (e.g. `1.5`, `"one"`) → `400`.
- **GA-11** An `{id}` that is not a GUID → `404` (the route does not match, so there is no such game).
- **GA-12** `row`/`col` off the board (e.g. `5, 7`) are **not** rejected by the Api: they reach the game, which answers `200` with `"rejection": "OutOfBounds"` (MM tests). The board size lives only in the game.

## Error mapping (all errors as problem details: `{ type, title, status, detail }`, content type `application/problem+json`)

| ID | Cause | Status |
|---|---|---|
| **GA-13** | `GameNotFoundException` (unknown game) | `404` |
| **GA-14** | `GameConcurrencyException` (changed by someone else) | `409` |
| **GA-15** | `InvalidRequestException` (e.g. VsBot without difficulty) and the input errors GA-7 – GA-10 | `400` |
| **GA-16** | `BotUnavailableException` (Normal without a Gemini key) | `503` |
| **GA-17** | anything else | `500`, logged; the body has no exception message, stack trace or settings |

## Deliberately not required

- Authentication, rate limiting, CORS (single device, Angular served by the same app).
- Listing or deleting games (no use case).
- Re-checking game rules in the Api (GA-12).
