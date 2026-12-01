# GeminiBotStrategy — acceptance criteria

**Status:** agreed (2026-11-29)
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

## Deliberately not required

- No tool or function calling: one structured reply is enough (decided in the requirements discussion).
- No conversation history between calls, no streaming, no retries inside the adapter (PlayBotTurn owns retries, R8).
- No live availability check (closed decision R9; can be added later inside `IsAvailableAsync`).
- No Gemini SDK: plain `HttpClient`, so the adapter stays small and testable.
