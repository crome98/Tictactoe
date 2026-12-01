# MinimaxBotStrategy (Hard bot) — acceptance criteria

**Status:** agreed (2026-11-28)
**Requirements:** R10 (Hard: plays perfectly and never loses)
**Input:** the bot turn context (board, bot's marker, legal moves, earlier rejections)
**Output:** a chosen move

- **MX-1** It is the strategy for **Hard** and is **always available** (it needs no outside service).
- **MX-2** On any board where the game is still in progress, it chooses an **empty cell on the board**: never a taken cell, never off the board.
- **MX-3** When it can win with this move, it **takes the win**.
- **MX-4** When it cannot win now but the opponent could win on their next move, it **blocks** that cell.
- **MX-5** It **never loses**: playing as O against every possible sequence of X moves, every game ends in a bot win or a draw.
- **MX-6** It plays for the marker it is given in the context, not a fixed one.

## How it works (Minimax)

Minimax answers one question for every empty cell: *"If I play here, and from then on both players play as well as possible, how does the game end?"* It then plays the cell with the best answer.

**1. Look ahead through every continuation.** For a candidate cell, the bot places its marker on a copy of the board (`Board.With`; the board is immutable, so nothing has to be undone), then imagines every reply the opponent could make, every answer to each reply, and so on until each line of play ends in a win, a loss or a full board. This forms a tree of possible games.

**2. Score the endings.** Each finished game gets a number from the bot's point of view:

| Ending | Score |
|---|---|
| Bot wins | `+10 − moves taken` |
| Draw | `0` |
| Bot loses | `−10 + moves taken` |

The "moves taken" part makes a quick win worth more than a slow one (so the bot finishes the game instead of wandering), and a slow loss less bad than a quick one (so, in a hopeless position, it holds out as long as possible). In this game a perfect bot never actually reaches a lost position, but the rule keeps its choices sensible.

**3. Pass the scores back up the tree, alternating max and min.**
- On the **bot's** turns it picks the **highest** score: it chooses its best move.
- On the **opponent's** turns it assumes the **lowest** score: the opponent is assumed to choose the move that is worst for the bot.

That alternation gives the method its name. Each cell's score is therefore "the best the bot can guarantee, whatever the opponent does".

**4. Play the best cell.** The cell with the highest score is returned. Equal scores keep the first cell found.

### A small example

```
X | X | .        O (the bot) to move. Empty cells: (0,2), (1,0), (1,2), (2,0), (2,1), (2,2)
. | O | .
. | . | .
```

- Playing anywhere except **(0,2)** lets X complete the top row on the next move: that line scores `−10 + 2 = −8`. Since the opponent is assumed to find it, those cells score `−8` (or worse).
- Playing **(0,2)** blocks the row. Searching on from there, best play on both sides ends in a draw: score `0`.
- `0` is the highest, so the bot plays **(0,2)**. That is MX-4 ("blocks"), and it falls out of the search; there is no separate blocking rule.

Likewise, when the bot has a move that completes its own line, that move scores `+10 − 1 = +9`, higher than anything else, which gives MX-3 ("takes the win").

### Why it is fast enough

A 3×3 board has at most 9! ≈ 362,880 move orders, and far fewer real games because most end early. The whole search takes milliseconds, so no shortcuts (pruning, caching) are used. A bigger board would need them.

## Deliberately not required

- When several moves are equally good, any of them may be chosen.
- No time limit is set; a 3×3 board is solved instantly.
