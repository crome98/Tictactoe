# Start screen (new-game panel) — acceptance criteria

**Status:** agreed and implemented (2026-12-02; layout and the choice controls replaced by `NewGameRedesign.md` on 2026-12-06; decisions: create at Start in parallel, no preselection)
**Requirements:** U3 (flow: mode first, then difficulty for VsBot only, then a "3, 2, 1, Go" countdown before the board), U7 (a Start button on the new-game panel starts the countdown and is disabled while it runs), U4 (animation welcome, reduced motion respected), R9 (Normal is unavailable without a Gemini key; the screen knows before the player presses Start, via `GET /api/bots`).
**Tested in:** Vitest component tests (HTTP stubbed with Angular's `HttpTestingController`, time with fake timers) and Playwright against the real backend. Tests only look at what the user sees and does and at the HTTP requests sent; the countdown is checked by waiting, never by reading component state.

## The choices

- **SS-1** `/` shows the new-game panel (a glass panel) under the header. It asks for the **mode** first: "Friend" or "Bot", as a radio group (real radio inputs in a fieldset with the legend "Mode"). Nothing is preselected, and **Start** is disabled until the choice is complete.
- **SS-2** Choosing **Bot** reveals a second radio group, "Difficulty", with "Normal" and "Hard". Choosing **Friend** shows no difficulty group (and if Bot was chosen before, the group disappears and its choice is forgotten).
- **SS-3** On opening, the app asks the Api which bots are available (`GET /api/bots`, once). **Normal** is selectable only when the Api says it is available. When it is not, it stays visible but disabled, with the visible hint "Not available right now". The screen never says why (no mention of keys, settings, Gemini or servers): the reason is the operator's business, not the player's. Hard follows the Api's answer too. Until the answer arrives the bot difficulties are disabled.
- **SS-4** If the availability check fails (network or server error), the panel shows "Can't connect right now. Check your connection and try again." with a **Retry** button; the bot difficulties stay disabled but **Friend** can still be started. Retry asks again.
- **SS-5** **Start** is enabled when the choice is complete: Friend, or Bot with an available difficulty.

## Starting

- **SS-6** Pressing **Start** starts the countdown: the panel shows "3", "2", "1", "Go", one per second, large and centered. While it runs **Start** and all choices are disabled (U7), and a screen reader is told each step (a polite live region).
- **SS-7** Pressing **Start** also creates the game right away (`POST /api/games` with `{ mode }` for Friend, `{ mode, difficulty }` for Bot), in parallel with the countdown. After "Go", the app opens `/game/{id}` for the game that was created. A double press (or Enter twice) creates exactly one game.
- **SS-8** `/game/{id}` opens the game. *(In this slice it was a placeholder with the heading "Game" and the game id; the playing slice, `PlayingScreen.md`, replaced it with the board.)*
- **SS-9** If creating the game fails, the countdown stops at once and the panel shows an error in an alert region; choices come back, **Start** is enabled again and nothing is lost:
  - `503` (Normal became unavailable after the check): "The Normal bot is not available right now. Pick another difficulty." The Normal option is shown disabled from then on;
  - any other failure, including no network: "Could not start the game. Try again."

  The messages are our own plain words. Nothing technical is ever shown to the player: no server or configuration details, no status codes, no error text from the Api or the network, no names of internal services.

## Look and feel

- **SS-10** Everything on the panel works with the keyboard: arrow keys move inside a radio group, Space chooses, Tab reaches **Start**, Enter presses it. Focus is always visible.
- **SS-11** In both themes the page passes the automated accessibility check (no violations, contrast included), also with the difficulty group shown and with the countdown running.
- **SS-12** With reduced motion preferred, the countdown steps still change every second but without animation (no scaling or fading).
- **SS-13** At 390 px wide nothing scrolls sideways or is cut off; the radio options and **Start** are at least 44 px high (touch targets).

## Deliberately not required

- The board and playing: next slice (the placeholder at `/game/{id}`).
- Player names or avatars on this screen, choosing who goes first (X is always the human or the first player).
- Skipping the countdown, remembering the last choice, a "back" step between mode and difficulty (both groups are on one panel).
- Reduced *transparency* (U4's other half) is a theme-level rule, not specific to this screen; it needs its own criterion in `GlacierTheme.md` (a gap found while drafting this).
- Custom fonts (U6 names Sora and JetBrains Mono): kept as in `GlacierTheme.md`, the system font stack.
