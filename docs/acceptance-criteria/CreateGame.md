# CreateGame — acceptance criteria

**Status:** agreed (2026-11-28)
**Requirements:** R1, R4, R5, R6, R9, R10
**Input:** mode (`VsFriend` | `VsBot`), difficulty (`Normal` | `Hard`, VsBot only)
**Output:** the new game's state

## Creating a game

- **CG-1** Creating a **VsFriend** game returns a new game that is in progress, with X to move, two human players with generated names, and no difficulty. The game is saved and can be loaded again by its ID.
- **CG-2** Creating a **VsBot Hard** game returns a game where X is the human and O is the bot, both with generated names, with difficulty Hard. It succeeds even when Gemini is not configured.
- **CG-3** Creating a **VsBot Normal** game succeeds when Gemini is available.

## Refusals (nothing is saved)

- **CG-4** **VsBot Normal** while Gemini is **unavailable** is refused with a "bot unavailable" error (API: `503`).
- **CG-5** **VsBot without a difficulty** is refused as an invalid request (API: `400`).

## Deliberately not required

- A **VsFriend** request that also carries a difficulty needs no special rule.
- The two players' names **may be the same**: whatever the generator returns is used as is.
