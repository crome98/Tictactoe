# Playing screen: losing and regaining the connection — acceptance criteria

**Status:** agreed (2026-12-06; decisions: playable on the player's own turn, quick retries capped at 5 s, wording as proposed, a failed recovery is retried with the same delays)
**Requirements:** R11 and A3 (the bot's move arrives by push; a lost turn is resumed with `POST …/bot-turn`), the client recovery protocol in `GameHub.md` ("Reconnecting"), the client-messages rule (plain words, nothing technical).
**Extends:** `PlayingScreen.md` (connects once) and `GameErrors.md` (a failure *while opening*: GE-2, with a manual **Retry**). This slice is about a connection that was working and then dropped while the game is open.
**The problem:** SignalR restores nothing by itself. After a drop the client has a new connection, its group membership is gone, and pushes sent meanwhile are lost. In a bot game that means the bot's move can be missed and the screen stays on "… is thinking…" forever.
**Tested in:** Vitest (the `MockGameHub` drops and regains the connection; time with fake timers; REST stubbed), a pure test of the retry delays, and Playwright against the real backend (a real WebSocket cut with `page.routeWebSocket`, a Hard-bot game played while the connection is down). Tests look at what the player sees and does and at the requests sent.

## What the player sees

- **GR-1** When the connection drops while a game is open, the screen says "Connection lost. Reconnecting…" next to the status (a polite live region, not an alert). The board and players stay on screen, exactly as they were. The words are our own: no connection ids, transports, errors or codes.
- **GR-2** When the connection is back and the game has been brought up to date (GR-5), the note disappears. If the board changed meanwhile (for example the bot moved), the player sees the new board and status.
- **GR-3** While reconnecting, the player can still play on their own turn: a click sends the move (`POST …/moves`) and the answer is shown as usual, and Restart works (they do not need the push channel). The usual rules for a playable cell apply (PL-11): on the bot's turn nothing is playable. In a bot game the status shows "{bot} is thinking…" after the human's move until the bot's move is known (it arrives with the recovery).

## Reconnecting

- **GR-4** The screen reconnects by itself and never gives up while it is open, and it retries quickly: after a drop it tries again after a short, growing wait, and keeps trying for as long as the screen is open. The wait before attempt *n* (counting from 1) is `min(5 s, 0.5 s × 2^(n−1))`, that is 0.5 s, 1 s, 2 s, 4 s, then 5 s every time, **made up to 20 % shorter at random** (so many clients do not retry together; the wait is never longer than the plain value, so 5 s is a hard maximum). The count starts again after a successful connection.
  *Tested on the delay rule on its own (a pure function: the plain values above; with the largest random draw 80 % of them; always between 80 % and 100 %; never more than 5 s for any attempt, however high) and through the screen with fake timers (a new connection attempt follows each wait, and again from 0.5 s after the next drop).*
  *How a drop is noticed is left to SignalR (a closed connection at once; a silently dead one by its keep-alive timeout, `GameHub.md`).*
- **GR-5** After every successful (re)connection the screen recovers, in this order (`GameHub.md`):
  1. join the game's group again,
  2. load the game (`GET /api/games/{id}`) and show it unless the screen already shows a newer version (PL-13),
  3. if it is the bot's turn, ask the Api to resume it (`POST /api/games/{id}/bot-turn`).

  The recovery is the same sequence as opening the game (PL-2); only the loading state is not shown again (the board stays visible).
- **GR-6** If the recovery's load fails (no network, server error), the note stays and the screen tries again with the same delays as GR-4 (the connection may be fine while the Api is not). If the game is gone (404) the screen switches to "We couldn't find this game." (GE-1). If the bot resume fails, GE-3 applies.
- **GR-7** Pushes that arrive during or after recovery follow PL-13 (older or other games are ignored), so a late push can never put an old board back.
- **GR-8** Leaving the screen (New game, closing the tab) stops everything: no more attempts, no recovery requests, the group is left and the connection closed (PL-3). A recovery already under way when the player leaves does not show anything and sends nothing more.
- **GR-9** The first connection attempt when opening a game is unchanged: if it fails, GE-2 applies (a message with a manual **Retry**); automatic reconnecting starts only for a connection that was up.

## Look and feel

- **GR-10** In both themes the page passes the automated accessibility check (contrast included) while "Connection lost. Reconnecting…" is shown. At 390 px wide nothing scrolls sideways and the note wraps instead of overflowing.
- **GR-11** The note does not move the board (it takes a place that already exists next to the status), so a cell the player is about to press does not jump.

## Deliberately not required

- Tuning how fast a silently dead connection is noticed (SignalR's own timeouts apply).
- A "Reconnect now" button, a countdown to the next attempt, or using the browser's online/offline signal.
- Showing how long the connection has been down.
- Pushing human moves or restarts, and two devices on one game (`GameHub.md`: later).
- Waking up after the computer sleeps beyond what the timers do by themselves.
