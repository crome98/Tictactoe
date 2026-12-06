# GeminiBotStrategy — acceptance criteria

**Status:** agreed (2026-11-29); GM-15 – GM-20 agreed (2026-12-06; decided: the rules only, no advice and no per-turn hints; generic win rule; the rules come first, then the goal, then the current game)
**Requirements:** R8 (retries, outages count as attempts), R9 (Normal unavailable without a key), R10 (Normal = Gemini), D8 (anti-corruption layer), A5 (`GeminiOptions` from `.env`)
**Implements:** `IBotStrategy` (`Difficulty`, `IsAvailableAsync`, `ChooseMoveAsync`)
**Settings:** `GeminiOptions` — `BaseUrl`, `Model`, `ApiKey`, `TimeoutSeconds` (from `Gemini__…` in `.env`)
**Tested in:** `Tictactoe.Infrastructure.IntegrationTests` with a `MockHttpMessageHandler` that records each request and returns a prepared reply. Never a real Gemini call.

## Availability

- **GM-1** The strategy is for difficulty Normal.
- **GM-2** It is available exactly when an API key is configured (not blank). Checking makes no network call. A missing key never stops the app from starting (R9).
- **GM-3** If asked for a move without a key anyway, it answers "failed: not configured" without sending a request.

## The request

- **GM-4** Each `ChooseMoveAsync` sends exactly one request, to the configured base URL and model.
- **GM-5** The API key is sent in a request header, never in the URL (URLs end up in logs).
- **GM-6** The request tells Gemini, in plain text: the board (three rows, each cell X, O or empty), which marker the bot plays, the legal moves as (row, col) pairs, that rows and columns count from 0, and every move rejected earlier in this turn with its reason (e.g. "(1,1) was rejected: cell occupied").
- **GM-7** Each request stands alone: it contains only what this call's `BotTurnContext` holds, nothing from earlier calls (stateless prompts, a fresh prompt for each attempt, as decided in the design review). The request sets `store: false`, because the Interactions API keeps requests and replies on Google's side by default (`store=true`).
- **GM-8** The request asks for a structured JSON reply with two whole numbers, `row` and `col`.

## The reply

- **GM-9** A reply with whole numbers `row` and `col` gives "success" with that position, even if the move is illegal or off the board. The game judges the move, and its rejection is fed into the next attempt (PB-3).
- **GM-10** Every expected failure is returned as "failed" with a short reason, never thrown. The reason names what went wrong, e.g. `Gemini error 429 rate_limit_exceeded`, `Gemini status incomplete`, `timeout`.
  - **May be retried** (Google: retry 408, 429 and 5xx): HTTP 408, 429 or any 5xx; the network failing; a timeout (GM-11); a 200 reply whose `status` is not `completed` (e.g. `failed`, `incomplete`); a `completed` reply that cannot be read (no text output, not JSON, `row` or `col` missing or not whole numbers).
  - **Do not retry** (Google: do not retry client errors): any other 4xx, e.g. 400 (including a safety block, which Gemini reports as HTTP 400 with code `safety`), 401 (key missing or invalid), 402, 403, 404 (`model_not_found`). Also "not configured" (GM-3).
  - The error `code` from Gemini's error body (`{"error": {"code", "message"}}`) is included in the reason when present.
- **GM-11** A reply that takes longer than `TimeoutSeconds` gives "failed: timeout".
- **GM-12** If the caller cancels (its cancellation token), the cancellation is passed on (not turned into "failed"): nobody is waiting for the move any more.
- **GM-13** The API key never appears in a failure reason or a log message.

## Settings and request details (from the Interactions API investigation, 2026-11-29)

- **GM-14** Requests go to `POST {BaseUrl}interactions` with `model`, `input` (the prompt), `store: false` and `response_format` = `{"type": "text", "mime_type": "application/json", "schema": {"type": "object", "properties": {"row": {"type": "integer"}, "col": {"type": "integer"}}, "required": ["row", "col"]}}`. The move is read from the text of the `model_output` step. `BaseUrl` includes the API version and defaults to `https://generativelanguage.googleapis.com/v1/` (the Interactions API is generally available in `v1`); `.env.example` suggests the model `gemini-3.5-flash-lite`.
  *The undocumented `Api-Revision` header is not sent.*

## A prompt that teaches the game (agreed 2026-12-06)

Today Gemini only sees the board, its marker and the legal moves. It is never told how a game is won or drawn, so its choice is close to a guess. The prompt now explains the rules (and nothing more: no advice, no hints about the board), so a move is chosen knowing how the game is won and drawn. Everything is plain text in the same single, stateless request (GM-7); only the prompt's content grows.

- **GM-15 The rules.** The prompt states the rules of the game in plain, generic words, with no fixed numbers of markers in them: the board is a square grid (its side length comes from `Board.Size`, as today, e.g. "3x3"); the two players take turns placing their own marker, X moves first; **a player wins when their marker fills a whole row, a whole column or a whole diagonal**; if the board is full and nobody has won, the game is a **draw**; the game ends at once when someone wins or the board is full.
- **GM-16 Who is who.** The prompt says which marker the bot plays *and* which marker the opponent plays ("You play O. Your opponent plays X.").
- **GM-17 The goal.** The prompt says what the bot is trying to do, in order of importance: win; otherwise never lose; otherwise draw.
- **GM-18 The order.** The prompt is written in this order: the fixed information first (what the game is), then this turn's facts (decided 2026-12-06; changed the same day from "facts first" to "rules first"):
  1. **The rules** (GM-15), starting with the board size.
  2. **The goal** (GM-17).
  3. **The current game:** which marker the bot plays and which the opponent plays (GM-16), the board, the legal moves, and the moves rejected earlier in this turn (GM-6).
  4. **The request:** the closing instruction to answer with the row and column of one legal move.
- **GM-19 The answer stays the same.** The prompt still ends by asking for the row and column of one legal move and keeps the legal-move list and the rejected moves of this turn (GM-6). The reply format, the request fields and every reply and failure rule (GM-8 – GM-14) are unchanged. It adds no advice and no statement about what is true on this particular board (no winning or blocking cells): Normal stays clearly weaker than Hard (Minimax) and the adapter does no game analysis (decided 2026-12-06). The prompt never contains the API key (GM-13) and nothing from earlier calls (GM-7).
- **GM-20 It stays small.** The whole prompt stays short plain text (well under 1,500 characters), so a request stays cheap and fast.

*Tested like GM-6:* the recorded request's prompt text contains the rules, both markers and the goal, with the board, legal moves and rejections as before, and in the order of GM-18 (the rules, then the goal, then the markers, board, legal moves and rejections, then the closing request). Never a real Gemini call.

## Deliberately not required

- No tool or function calling: one structured reply is enough (decided in the requirements discussion).
- No conversation history between calls, no streaming, no retries inside the adapter (PlayBotTurn owns retries, R8).
- No live availability check (closed decision R9; can be added later inside `IsAvailableAsync`).
- No Gemini SDK: plain `HttpClient`, so the adapter stays small and testable.
