# RandomNameGenerator — acceptance criteria

**Status:** agreed (2026-11-29)
**Requirements:** R4 (auto-generated display names through a swappable generator; duplicates allowed)
**Implements:** `INameGenerator.Generate(PlayerKind kind)`
**Tested in:** `Tictactoe.Infrastructure.IntegrationTests`, through `INameGenerator` only

- **NG-1** A human gets a two-word name, "<Descriptor> <Animal>", e.g. "Nova Fox", "Ember Lynx": each word starts with a capital letter, separated by one space.
- **NG-2** A bot gets a two-word name, "<Machine word> <Animal>", e.g. "Unit Kestrel", "Core Otter", so a bot can be told apart from a human by name alone. A machine word is never used for a human.
- **NG-3** Every name is at most 20 characters, so it fits the UI's player card.
- **NG-4** Names vary: over 100 names of one kind, at least 10 are different.
- **NG-5** The same name may come out twice, even in one game (CreateGame allows this). Nothing is remembered between calls.
  *Not tested: it allows something rather than requiring it.
- **NG-6** Calls from many requests at the same time all give valid names (the generator is shared by the whole app).

## Deliberately not required

- No external service and no LLM: the word lists are fixed in code.
- No user-chosen names (R4: names are generated).
- A predictable order for tests: Application tests use their own `FixedNameGenerator`.
