# Game hub (SignalR push) — contract

**Status:** agreed (2026-11-29)
**Requirements:** R11 (human move answered at once, bot move pushed: "bot is thinking"), A3 (background + push), A4 (`IGameNotifier` implemented in Api)
**Scope:** the push channel only. When a push happens is already specified and tested (PlayBotTurn PB-1, PB-4, PB-8).
**Tested in:** `Tictactoe.Api.FunctionalTests` with a real SignalR client (`Microsoft.AspNetCore.SignalR.Client`) connected to the test server. Bot games use Hard (Minimax), so no Gemini is involved.

## Contract

| ID | What | Shape |
|---|---|---|
| **GH-1** | Hub address | `/hubs/game` |
| **GH-2** | Client → server: watch a game | `JoinGame(gameId: GUID)` — adds this connection to that game's group |
| **GH-3** | Client → server: stop watching | `LeaveGame(gameId: GUID)` (also happens automatically on disconnect) |
| **GH-4** | Server → client: the game changed | event `GameUpdated` with `{ game, usedFallback }`, where `game` has the same JSON shape as the REST API (camelCase, string enums, GA-1) |

## Behavior

- **GH-5** After a human move in a VsBot game, a client that joined that game receives `GameUpdated` with the bot's move on the board, `isBotTurn` false and `usedFallback` false (Hard bot).
- **GH-6** A client that joined a *different* game receives nothing.
- **GH-7** A client that left the game (GH-3) receives nothing.
- **GH-8** Joining an unknown game ID is allowed and harmless (the client simply never receives anything). The hub does not look games up.

## Reconnecting (added 2026-11-29)

SignalR does not restore anything by itself: a reconnected client has a new connection ID, its group memberships are gone, and pushes sent while it was away are lost. The server guarantees what the client's recovery needs:

- **GH-9** Calling `JoinGame` again for the same game is harmless: each push still arrives once.
- **GH-10** A new connection (what a client has after reconnecting) that joins an existing game receives that game's later pushes.
- Dead connections are detected with SignalR's defaults (keep-alive every 15 s, client timeout 30 s), so they are cleaned up instead of lingering.

**Recovery protocol for the client** (implemented in step 6, Angular):
1. Reconnect automatically and never give up: exponential backoff with jitter, capped at about 30 s; if the connection still closes, start it again. Show a "reconnecting…" state in the UI.
2. After every (re)connect: call `JoinGame` again, then resync with `GET /api/games/{id}`.
3. If the resynced game is still on the bot's turn, call `POST /api/games/{id}/bot-turn` (resume a lost turn, A3).

## Deliberately not required

- Pushing human moves or restarts: the device that made them already has the REST response (single device, R3). Added with two-device support later.
- Authentication or group authorization: single device; game IDs are unguessable GUIDs.
- Delivery guarantees: a missed push is recovered by `GET /api/games/{id}` or `POST /api/games/{id}/bot-turn` (A3).
