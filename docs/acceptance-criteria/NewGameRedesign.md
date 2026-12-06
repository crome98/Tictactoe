# New game page redesign, mobile support and control edges — acceptance criteria

**Status:** agreed and implemented (2026-12-06; changed the same day by the user: the mode and difficulty choices are buttons, not radio inputs; the user chose proposal A "Choice cards" and asked that the screen never shrinks when switching between Friend and Bot; decisions: friendly lines as proposed, Bot card says "Play with the bot.", Start not pinned, landscape two columns)
**Requirements:** U1 (glass look), U3 (flow), U7 (works on a phone), the WCAG rule for non-text contrast (a control's edge is 3:1 against what is behind it).
**Changes:** `StartScreen.md` SS-1 (the mode and the difficulty are buttons, not radio inputs), SS-2 (Friend shows a friendly line where Bot shows the difficulty), SS-3 (layout only), SS-6 (what the countdown replaces), SS-10, SS-13 and the new layout below. Everything else in `StartScreen.md` (availability from `GET /api/bots`, the countdown timing, creating the game in parallel, the error messages and their wording) stays exactly as agreed.
**Also touches:** `GlacierTheme.md` (new TH-14, control edges), `PlayingScreen.md` (cells, chips and buttons take the stronger edges; landscape layout).
**Tested in:** Vitest (the choices and what they enable) and Playwright (real CSS: sizes, positions, contrast, viewports). Tests look at what the player sees: sizes and positions of what is on screen, not component state.
**Proposal page:** https://claude.ai/artifact/5LYUkrR1HrqBTQw4FP61Ln

## The new game panel

- **NG-1 Mode as two cards.** The panel (a glass panel under the header, headed "New game") asks for the mode with two large cards in a fieldset with the legend "Mode": **Friend** ("Take turns on this screen.") and **Bot** ("Play with the bot."). Each card is a real **button** (`<button type="button">`) whose name is its title and description; the chosen one is announced as pressed (`aria-pressed="true"`, the other `"false"`). Pressing a card (click, tap, Enter or Space) chooses that mode; pressing the chosen card again changes nothing. Nothing is preselected (SS-1). The chosen card is marked by more than color: a thicker edge and a check mark.
- **NG-2 The space under the cards is always filled and never changes size.** Below the cards, in every state, the panel has one section of fixed height that shows:
  - **No mode chosen yet:** a friendly line, "Choose who you want to play against." (plain text, no controls).
  - **Friend:** a friendly line, "Enjoy a good time with your friend!" (plain text, no controls, and no difficulty at all: a difficulty makes no sense against a person).
  - **Bot:** the "Difficulty" section: its legend, a segmented control of two real **buttons**, **Normal** and **Hard** (the chosen one announced as pressed, `aria-pressed`; an unavailable one is `disabled`), and one hint line under it. The options follow the availability from the Api (SS-3: until the answer arrives both are disabled; an unavailable one stays visible but disabled, and the hint says "Not available right now"). With nothing to say, the hint line stays empty but keeps its height.
  - Switching to Friend forgets a difficulty that was chosen (as SS-2 says), and switching back to Bot shows it unchosen.
  - **Nothing moves:** the height of the panel and the position and size of every other element on it (the cards, **Start**) are the same in all three states. Moving from no mode to Friend to Bot and back changes only what the section shows.
- **NG-3 Start.** **Start** is the last element of the panel, as wide as the panel, at least 44 px high, and enabled exactly as in SS-5. It is not pinned to the screen edge.
- **NG-4 Countdown in the same box.** Pressing **Start** replaces the choices with the large "3, 2, 1, Go" (SS-6) inside the same panel, **at the same height**: the panel does not grow or shrink when the countdown starts or ends, and no empty strip is reserved while the choices are shown. The countdown is still announced politely (a status region). If creating the game fails (SS-9), the choices come back exactly as they were, with their choice kept, and the error is shown as before.
- **NG-5 The failure notices keep their place.** The notice of SS-4 (can't check the bots, with **Retry**) and the errors of SS-9 may add a line to the panel when they appear; only a mode switch must not change the size (NG-2).
- **NG-6 Keyboard.** Tab reaches each mode card in turn (two stops; Enter or Space presses the focused card), then, in Bot mode, each difficulty button (a disabled one is skipped; Enter or Space presses), then **Start**. There are no radio inputs on the panel and no arrow-key navigation. A visible focus ring on every one, in both themes.
- **NG-7 Width.** On a desktop the panel is centered with a comfortable maximum width (the same `--content-max-width` as the shell) and is exactly as tall as its content.

## Control edges (the light-theme problem) — GlacierTheme.md TH-14

- **TH-14** In both themes the edge of every control (mode cards, the segmented control, board cells, **Start**, **Restart**, **New game**, player chips, the theme toggle) has a contrast of at least **3:1** against the panel behind it (WCAG 1.4.11), and so does the edge of the selected state. Today the light theme fails this: a translucent white edge on a near-white panel measures about 1:1. A selected card or option is also marked by more than color (NG-1). New theme tokens (`--color-control-edge`, `--color-control-fill`) are defined in `light.css` and `dark.css` and used instead of the glass edge on controls; the glass panels keep their soft edge.
  *Tested in the browser: for each control kind, the computed edge color against the panel's solid surface color (the color behind the glass), in both themes, is at least 3:1. The look is also checked by eye.*

## Mobile (every screen)

- **MB-1 Sizes.** At 360 × 740, 390 × 844 and 430 × 932 (portrait) and 844 × 390 (landscape), on the start screen and the playing screen (in progress, won, with an error, reconnecting): nothing scrolls sideways, nothing is cut off, and every control is at least 44 px high.
- **MB-2 Safe areas and viewport.** The page declares `viewport-fit=cover`; its side and bottom padding add the device's safe-area insets so content clears a notch and the home bar; page heights use dynamic viewport units (`dvh`) so a browser's address bar does not hide the bottom of the page.
- **MB-3 Touch.** Buttons, links and board cells use `touch-action: manipulation` (a quick second tap is a second move, not a zoom). Nothing depends on hover. A press is shown by the control itself, in its own rounded shape (it shrinks very slightly while pressed); the browser's own tap highlight, a gray rectangle that ignores rounded corners, is turned off (`-webkit-tap-highlight-color: transparent`).
- **MB-4 Landscape.** On a short screen (844 × 390) the playing screen uses two columns, the board on one side and the players, status, notes and buttons on the other, so the whole game is visible without scrolling vertically. In portrait it stays one column. The board is as large as the space allows, but never larger than the smaller of its available width and height.
  *Tested in the browser at 844 × 390: the board, the status and both buttons are inside the viewport without scrolling.*

## Deliberately not required

- The two-column desktop layout with a board preview (proposal C), the wizard (B), remembering the last choice, avatars.
- A pinned Start button at the bottom of the screen (the panel is short, so Start is already within a thumb's reach).
- Changing the playing screen's design beyond the edges (TH-14) and the landscape layout (MB-4).
- Forced-colors mode; custom fonts (the system font stack stays).
