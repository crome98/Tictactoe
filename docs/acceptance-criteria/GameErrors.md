# Playing screen: when something goes wrong — acceptance criteria

**Status:** agreed (2026-12-06; decisions: 409 refreshes quietly and reuses the rejected-move text, bot unavailable keeps the board visible, Retry repeats the whole opening)
**Requirements:** the client-messages rule (plain, friendly, nothing technical shown), `GamesApi.md` GA-13 – GA-16 (404 unknown game, 409 changed by someone else, 400, 503 bot unavailable), A3 (a lost bot turn is resumed with `POST …/bot-turn`).
**Extends:** `PlayingScreen.md` (the happy path and PL-12, a *rejected* move, which is a normal answer, not an error). Today a failed request just unlocks the board, and a failed connection leaves "Loading game…" forever.
**Tested in:** Vitest (failed replies flushed with `HttpTestingController`, a `MockGameHub` that fails to connect) and Playwright against the real backend (a real unknown game id gives a real 404; other failures by intercepting the browser's requests). Tests look at what the player sees and does and at the requests sent.

**The rule for every message here:** our own plain words, saying what the player can do. Never a status code, never text from the Api or the network, never a mention of servers, hubs, connections' internals, configuration or keys. The same rule is tested the same way as in `StartScreen.md` SS-9 (no technical words anywhere on the page).

## Opening the game

- **GE-1** If the game does not exist (`GET` answers 404, e.g. a mistyped or old link), the screen shows "We couldn't find this game." in an alert region and a **New game** link to `/`. No board, no Restart.
- **GE-2** If the game can't be loaded for any other reason (no network, server error) or the push channel can't be connected at all, the screen shows "Can't load the game right now. Check your connection and try again." in an alert region and a **Retry** button. **Retry** repeats the whole opening (connect, join, load, and resume the bot's turn if it is the bot's), and the loading state is shown while it runs. If it fails again, the same message is shown again. A **New game** link is shown too.
- **GE-3** If resuming the bot's turn fails after the game loaded (`POST …/bot-turn`):
  - `503` (the bot became unavailable): the board stays visible, and the screen says "The bot is not available right now. You can start a new game with another opponent." with the **New game** link (and Restart still works);
  - any other failure: "Can't reach the bot right now. Try again." with a **Retry** button that sends the resume again.

  Both messages are shown next to the status, and go away once the bot's move arrives (push) or the player restarts.

## Playing

- **GE-4** If sending a move fails (no network, server error), the move did not happen: the board is playable again exactly as before, and the screen says "Couldn't send your move. Try again." The message goes away on the next successful move or restart.
- **GE-5** If a move answers 409 (the game was changed at the same moment), the screen asks the Api for the game again and shows it, and says "That move isn't possible. Try another cell." (the same plain text as a rejected move, PL-12). If that refresh fails as well, GE-4's message is shown.
- **GE-6** If restarting fails (no network, server error), the game stays as it was, the confirmation (if shown) closes, and the screen says "Couldn't restart the game. Try again." It goes away on the next successful move or restart.
- **GE-7** If a move or a restart answers 404 (the game disappeared, e.g. the Api was restarted), the screen switches to GE-1's "We couldn't find this game." with the **New game** link.
- **GE-8** After any failure the player can carry on: nothing is stuck locked, no request is repeated by itself, and a double click still sends one request.

## Look and feel

- **GE-9** Messages are announced to screen readers (alert region) and are visible without moving the layout of the board.
- **GE-10** In both themes the page passes the automated accessibility check in the "can't load" state (with Retry), in the "not found" state, and with a failure message above the board.
- **GE-11** At 390 px wide nothing scrolls sideways and **Retry** and **New game** are at least 44 px high.

## Deliberately not required

- Losing and regaining the push connection **after** the game opened (reconnect, "reconnecting…", re-join, resync): the next slice.
- Retrying by itself, offline detection, remembering a failed move to send later.
- Telling the player *why* something failed (never).
- The start screen's own failures: done in `StartScreen.md` SS-4 and SS-9.
