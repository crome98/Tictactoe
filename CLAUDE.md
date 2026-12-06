# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Purpose

A low-level-design (LLD) learning exercise: a Tic-tac-toe game in C# (.NET 10) with Clean Architecture and DDD, an Angular UI, and a bot opponent. The design has been fully reviewed; implementation is being done step by step, so most of the target design below does not exist in code yet.

The agreed design (requirements R1–R11, DDD decisions D1–D8, architecture A1–A6, UI U1–U7, UML and sequence diagrams) is recorded at https://claude.ai/artifact/R8eAsFk8ghHLM5GrGLjxyf. The UI style sample (palette "Glacier") is at https://claude.ai/artifact/Xex8QabLeycJbhxQDsKXbw. When this file and the code disagree, the design page wins; when the design page and the user disagree, ask.

## Commands

```bash
dotnet build                                   # build the whole solution (Tictactoe.slnx)
dotnet run --project Tictactoe.Api             # run the API (http://localhost:5231, see launchSettings.json)
dotnet test                                    # all four test projects
dotnet test --filter "FullyQualifiedName~<TestName>"   # a single test
```

Client (in `Tictactoe.Api/ClientApp`; npm needs its cache writable): `npm start` (dev server :4200, proxies `/api` and `/hubs` to :5231), `npm test` (Vitest, once), `npm run lint` (ESLint + Stylelint), `npm run build` (writes `Tictactoe.Api/wwwroot`), `npm run e2e` (Playwright: starts the real Api with no Gemini key plus the dev server; port 5231 must be free), `npm run api:generate` (NSwag Angular-template client, Observables on `HttpClient`, from a running Api's `/openapi/v1.json`; the generated file `src/app/api/generated/api.ts` is committed, never hand-edited, excluded from lint).

New projects must be added to `Tictactoe.slnx`.

## Architecture

Projects and dependency direction (references point inward only):

- `Tictactoe.Domain` → nothing. Game rules only.
- `Tictactoe.Application` → Domain. Use cases, ports (interfaces), DTOs, bot retry loop, Minimax.
- `Tictactoe.Infrastructure` → Application. Adapters: in-memory repository, Gemini client, name generator, background bot-turn scheduler.
- `Tictactoe.Api` → Application, Infrastructure. Composition root: minimal-API endpoint groups, SignalR hub, exception handler, DI (`AddApplicationServices`, `AddInfrastructureServices`, `AddWebServices`). Angular app will live in `Tictactoe.Api/ClientApp`.
- Tests: `Tictactoe.Domain.UnitTests`, `Tictactoe.Application.UnitTests`, `Tictactoe.Infrastructure.IntegrationTests`, `Tictactoe.Api.FunctionalTests` (xUnit, plain `Assert`).

Jason Taylor's Clean Architecture template is the reference for structure, with two deliberate differences: no MediatR (endpoints inject `IUseCase<,>` interfaces) and a repository (`IGameRepository`) instead of using an EF DbContext in use cases.

### Domain model (target)

- `Game` is the only aggregate root and the only way to change game state. It owns an immutable `Board`, two `Player` entities and a `GameSettings` value object.
- `Game.MakeMove(PlayerId, Position)` returns a `MoveResult`. Rejections (`GameOver`, `NotYourTurn`, `OutOfBounds`, `CellOccupied`) are returned, not thrown. All bounds checking is in `Game`/`Board`; `Position` is plain data and knows nothing about board size.
- `Marker` is `None = 0, X, O` (None = empty cell). `GameMode` is `VsFriend | VsBot`; `Difficulty` is `Normal | Hard` and exists only in VsBot (`GameSettings.VsFriend()` / `VsBot(d)` are the only constructors).
- X always moves first; in VsBot the human is X. `Restart()` is allowed at any time and keeps players and settings.
- No move history and no `LastMove`. No domain services, no domain events yet (planned for two-device support).
- `Game.Version` supports optimistic concurrency; the repository increments it on `UpdateAsync` and refuses stale saves.

### Bot

- Normal = Gemini (Google), Hard = Minimax. Both implement `IBotStrategy` and return `BotMoveResult` (`Success(position)` or `Failed(reason)`).
- `PlayBotTurn` retries up to `Bot:MaxAttempts` (3), then plays a random legal move and reports `UsedFallback`. After a failed attempt it waits with exponential backoff and jitter (`Bot:RetryBaseDelayMs` 500, `Bot:RetryJitter` 0.2) through `TimeProvider`; a rejected move is retried at once, and a failure marked `CanRetry = false` (Google: do not retry client errors) goes straight to the fallback. Each Gemini call is stateless: a fresh prompt, written in this order: the rules of the game, the goal, then the current game (markers, board, legal moves, rejected moves), then the request; no advice and no hints about the board (so Normal stays weaker than Hard), see GM-15 – GM-20.
- The bot turn runs in the background (scoped `Task.Run` via `IBotTurnScheduler`) and its result is pushed over SignalR (`IGameNotifier`). A lost turn is resumed by `POST /api/games/{id}/bot-turn`.
- Everything Gemini-specific stays inside `GeminiBotStrategy` (anti-corruption layer). Gemini base URL, model and API key come from a git-ignored `.env` file (`Gemini__BaseUrl`, `Gemini__Model`, `Gemini__ApiKey`). A missing key must not stop startup; it only blocks Normal games.

## Conventions

- Workflow for every change: **define acceptance criteria → write the tests → implement.** Write the acceptance criteria first (plain-language, observable outcomes) in `docs/acceptance-criteria/<UseCase>.md`, one file per use case, with IDs like `CG-1`, and get the user's agreement (the file's Status line says whether it is agreed); then write tests that express exactly those criteria and confirm they fail; only then write the code that makes them pass.
- Test behaviors, not implementations: go through public methods and assert observable outcomes (results, state, what was saved or pushed). No tests of private methods, internal fields or call counts.
- Test doubles are hand-written classes named `Mock...` (e.g. `MockGameRepository`) in a `Mocks/` folder. No mocking library.
- Use cases are `internal sealed` classes implementing `IUseCase<TRequest, TResponse>` or `IUseCase<TRequest>`, each with one public request record (`MakeMoveRequest`, ...). Callers depend on the interface. Only `AddApplicationServices` (and unit tests, via `InternalsVisibleTo`) may call a use-case constructor; an ArchUnitNET test (`Setup/UseCaseCreationTests`) enforces this. Implementations behind a port (Minimax, resolver, later Infrastructure adapters) are `internal` too.
- Angular: every component is `ChangeDetectionStrategy.OnPush`, with state in signals (`signal`, `computed`, `input()`, `output()`). No `any` (use real types or narrowed `unknown`; ESLint `no-explicit-any` is an error). All styling in `.css` files (component `styleUrl` or global theme files), templates in `.html` files; no `style="…"`, `[style.…]`, `[ngStyle]` or inline `styles`/`template`; change the look by toggling classes. Design tokens: `src/styles/tokens.css` is the source and the only file with raw values (palette, spacing scale, radii, …); `src/styles/themes/light.css` and `dark.css` define theme tokens (`--color-…`) that refer to it. Component CSS uses `var(--…)` only: theme tokens for colors, the source scale for sizes; never color literals, `px`/`rem` values or palette tokens directly (Stylelint enforces it). Client tests check what the user sees (DOM, clicks, HTTP requests sent), never component fields or signals.
- Client messages: text shown to the player is plain and friendly and never exposes technical or server details (configuration such as the Gemini key, status codes, Api or network error text, internal service names). Say what the player can do, not what failed inside.
- Use the domain's own words in code (see the glossary on the design page): `MakeMove`, `CurrentTurn`, `GameStatus.Draw`, `VsBot`.

## Current code state

- Domain is implemented in `Tictactoe.Domain/Games/` (namespace `Tictactoe.Domain.Games`, plural to avoid clashing with the `Game` class) and covered by `Tictactoe.Domain.UnitTests`. `Game.Winner` is a `Player?`; `Game.WinningPositions` (derived, never stored) lists every cell of every line the winner completed and `GameDto.WinningCells` carries it as indexes. Storage goes through `Game.ToSnapshot()` / `Game.FromSnapshot()` (`GameSnapshot`, `PlayerSnapshot`); `Board.ToCells`/`FromCells` and `Player.ToSnapshot`/`FromSnapshot` are `internal` helpers for that.
- Application is implemented and covered by `Tictactoe.Application.UnitTests` (hand-written test doubles in its `Mocks/` folder): ports in `Common/Interfaces`, exceptions in `Common/Exceptions` (`GameNotFoundException` 404, `GameConcurrencyException` 409, `BotUnavailableException` 503, `InvalidRequestException` 400), use cases `CreateGame`, `GetGame`, `MakeMove`, `RestartGame` in `Games/`, and `PlayBotTurn`, `ResumeBotTurn`, `GetBots`, `MinimaxBotStrategy`, `BotStrategyResolver`, `BotOptions` in `Bots/`. `DependencyInjection.AddApplicationServices(BotOptions)` registers it all (Api reads the `Bot` section and passes it in).
- Infrastructure is implemented and covered by `Tictactoe.Infrastructure.IntegrationTests` (all classes `internal`): `Persistence/InMemoryGameRepository` (one ConcurrentDictionary of entries, each holding a game snapshot and its own lock), `Naming/RandomNameGenerator`, `Bots/BackgroundBotTurnScheduler` (Task.Run, new DI scope per turn, errors logged), `Bots/Gemini/GeminiBotStrategy` (Interactions API `POST {BaseUrl}interactions`, plain HttpClient from `IHttpClientFactory` because the strategy is a singleton, `store: false`, retryable vs do-not-retry failures). `DependencyInjection.AddInfrastructureServices(IConfiguration)` registers them and validates the `Gemini` section; a missing key never stops startup.
- Api: `Program.cs` is the composition root: reads `.env` from the content root as configuration (DotNetEnv, environment variables win), `Bot` section → `BotOptions`, then `AddApplicationServices`, `AddInfrastructureServices`, `AddWebServices` (`Tictactoe.Api/DependencyInjection.cs`). Endpoints: `Endpoints/GamesEndpoints` (`/api/games` group: create 201, get, moves (200 also when rejected), restart, bot-turn 202; `{id:guid}`) and `Endpoints/BotsEndpoints` (`GET /api/bots`: each difficulty with `available`, contract in `docs/acceptance-criteria/GetBots.md`), errors via `Errors/ApiExceptionHandler` as problem details (404/409/400/503/500, contract in `docs/acceptance-criteria/GamesApi.md`); JSON enums as strings only. Push: `Realtime/GameHub` at `/hubs/game` (`JoinGame`/`LeaveGame`, groups `game-{id}`) and `Realtime/SignalRGameNotifier` sending `GameUpdated { game, usedFallback }` (contract and client reconnect protocol in `docs/acceptance-criteria/GameHub.md`). Covered by `Tictactoe.Api.FunctionalTests` (`TestApp` = `WebApplicationFactory` with a temp content root). Settings template: `.env.example`.
- Client: Angular 22.3.0 app in `Tictactoe.Api/ClientApp` (standalone, zoneless, OnPush, Vitest, Playwright e2e in `e2e/*.e2e.ts`). Styles: `src/styles/tokens.css` (source), `themes/light.css`, `themes/dark.css`, `styles.css` (imports them). The Api serves the build (`UseDefaultFiles`, `UseStaticFiles`, fallback to `index.html` for every path except `/api/**` and `/hubs/**`). Theme: `theme/theme.service.ts` (signals; follows the OS until the user clicks, then the choice wins and is stored in localStorage as `tictactoe.theme`; `data-theme` on `<html>` only after a choice) and `theme/theme-toggle` in the header; `.glass` class in `styles.css`. Start screen: `start/start-screen` at `/` (mode, difficulty for Bot, availability from `GET /api/bots`, 3-2-1-Go countdown, game created at Start in parallel, opens `/game/:id` after Go; errors in plain words) and `game/game-screen` at `/game/:id` (the board: connects to the hub and joins before loading the game, resumes a bot turn, shows the Api's `winningCells`, Restart asks first unless there is nothing to lose; it decides no game rules). The push channel is behind the abstract `GameHub` (`game/game-hub.ts`), implemented by `SignalRGameHub` (`@microsoft/signalr`, `/hubs/game`) and replaced in tests by the hand-written `src/testing/mock-game-hub.ts`. Only bot moves are pushed; human moves and restarts come from the REST answers. A lost connection (`GameHub.dropped`) makes the screen show "Connection lost. Reconnecting…" and retry forever (`game/reconnect-delay.ts`: 0.5 s doubling to a 5 s maximum, up to 20 % shorter at random), then recover like opening (join, GET, resume the bot's turn); failures while opening or playing are told in plain words (`GameErrors.md`, `GameReconnect.md`). Criteria: `docs/acceptance-criteria/ClientSetup.md`, `GlacierTheme.md`, `StartScreen.md`, `PlayingScreen.md`, `WinningLine.md`, `GameErrors.md`, `GameReconnect.md`. Testing notes: the generated `ApiClient` sends JSON text and reads replies as blobs through `FileReader` and only reads a created game from a `201`, so Vitest stubs reply with `Blob`s and status 201, and fake only `setTimeout`-style timers. The Api calls `UseRouting` after `UseStaticFiles` and its client fallback skips `/api`, `/hubs` and file-like paths (the fallback route would otherwise shadow real files). The Api's OpenAPI schemas say `additionalProperties: false` so the generated client has no `[key: string]: any`. In functional tests, `TestApp.Environment` must not be Development when testing the client build (Development also serves the project's real wwwroot).
