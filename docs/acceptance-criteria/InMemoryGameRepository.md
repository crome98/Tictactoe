# InMemoryGameRepository — acceptance criteria

**Status:** agreed (2026-11-29)
**Requirements:** R6 (multiple games, in memory now, database later), D6 (one repository per aggregate), decision 5 (optimistic concurrency with `Game.Version`)
**Implements:** `IGameRepository` (`GetAsync`, `CreateAsync`, `UpdateAsync`)
**Tested in:** `Tictactoe.Infrastructure.IntegrationTests`, through `IGameRepository` only

## Storing and loading

- **IR-1** A created game can be loaded by its ID, with the same players, settings, board, turn, status, winner and version.
- **IR-2** Loading an ID that was never created gives nothing (null), not an error.
- **IR-3** Several games are kept side by side; changing one never changes another.
- **IR-4** Creating a game with an ID that already exists fails and leaves the stored game as it was. (A programming mistake, not a player error.)

## Copies, not shared objects

- **IR-5** Changing a game object after creating or saving it does not change what is stored until `UpdateAsync` is called with it.
- **IR-6** Two loads of the same game give two independent objects: a move on one is not visible on the other.

## Versions and conflicts

- **IR-7** Each successful `UpdateAsync` stores the changes and the version goes up by exactly 1. The game object that was passed in keeps its old version; callers reload to see the new one (as the use cases already do).
- **IR-8** Saving a game whose version is not the stored version (someone else saved first) fails with a "conflict" error (`GameConcurrencyException`, API `409`) and the stored game stays as it was.
- **IR-9** When many saves of the same loaded version run at the same time, exactly one succeeds and all others get a conflict. The stored version goes up by exactly 1.
  *Tested by running the race 2,000 times (16 saves each), because a race shows up only some of the time. Checked against a deliberately non-atomic save, which this test caught in every run.*

## Design note (not testable)

- Locking is per game (decided 2026-11-29): each stored game is an entry holding its snapshot and its own lock, in one `ConcurrentDictionary`. Saving one game never makes another wait. The lock is created with the game and lives as long as the game, so it has no lifecycle of its own to manage. Waiting a few microseconds is not observable, so no test covers the "per game" part; IR-9 guards that each game's check-and-save stays atomic.
- Considered and dropped: a separate lock dictionary whose records are removed when unused (keyed lock with reference counting). It solves record pile-up, which does not happen here because games are never removed, and it adds a removal race that tests could not show.
