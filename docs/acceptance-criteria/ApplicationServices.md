# AddApplicationServices — acceptance criteria

**Status:** agreed (2026-11-29)
**Requirements:** A2 (use cases, no MediatR), A4 (DI and lifetimes), A5 (configurable retry limit)
**Input:** the service collection and the `BotOptions` read by Api from the `Bot` section
**Output:** every Application service is registered

## Shape of a use case (decision: option C, 2026-11-29)

- Every use case is an `internal sealed class` implementing one of two public interfaces in `Common/Interfaces`:
  `IUseCase<TRequest, TResponse>` (CreateGame, GetGame, MakeMove, RestartGame, GetBots — added 2026-11-29) or `IUseCase<TRequest>` (PlayBotTurn, ResumeBotTurn, which return nothing).
- Each use case takes one public request record: `CreateGameRequest(Mode, Difficulty?)`, `GetGameRequest(GameId)`, `MakeMoveRequest(GameId, Row, Col)`, `RestartGameRequest(GameId)`, `PlayBotTurnRequest(GameId)`, `ResumeBotTurnRequest(GameId)`, `GetBotsRequest()`.
- Callers (Api endpoints, the Infrastructure scheduler) depend only on the interface, e.g. `IUseCase<MakeMoveRequest, MakeMoveResponse>`, never on the class.
- The behavior of each use case is unchanged; its own criteria file still applies.

## Registration

Tested by building a real service container with `AddApplicationServices` plus mocks for the ports that Infrastructure will provide (repository, name generator, scheduler, notifier, Gemini strategy).

- **AS-1** After registration, each use case can be obtained from a request scope through its interface.
- **AS-2** The container passes scope validation and build-time validation (no captive dependencies, nothing missing), so lifetime mistakes fail at startup.
- **AS-3** The Hard difficulty resolves to the Minimax strategy without anything from Infrastructure. Normal comes from Infrastructure (Gemini) and is not registered here.
- **AS-4** The `BotOptions` passed in decide how many attempts the bot gets per turn. Without a `Bot` section the default is 3.
- **AS-5** A `MaxAttempts` below 1, a `RetryBaseDelayMs` below 0, or a `RetryJitter` outside 0–1 is a setup error, reported at startup (when `AddApplicationServices` is called). *(Delay and jitter added 2026-11-29.)*

## Who may create a use case

- **AS-6** Use cases are created only by the DI container. Other projects cannot (the classes are `internal`), and inside Application no code outside the DI registration calls a use-case constructor (checked by an architecture test). Unit tests are allowed to create use cases directly with mocks.
