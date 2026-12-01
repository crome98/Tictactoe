# AddInfrastructureServices — acceptance criteria

**Status:** agreed (2026-11-29)
**Requirements:** A4 (DI and lifetimes), A5 (Gemini settings from configuration), R6, R9, IR-11 (moved here from InMemoryGameRepository)
**Input:** the service collection and the app configuration (`AddInfrastructureServices(this IServiceCollection, IConfiguration)`)
**Output:** every Infrastructure adapter is registered behind its Application port

Tested by building a real service container with `AddApplicationServices` + `AddInfrastructureServices` + a mock `IGameNotifier` (the real notifier is SignalR, in Api), using in-memory configuration. Gemini HTTP calls go to a `MockHttpMessageHandler`, never the real Gemini.

## Registration

- **IS-1** The container passes scope validation and build-time validation together with `AddApplicationServices` (nothing missing, no captive dependencies).
- **IS-2** There is one game store for the whole app: a game created through one request scope can be loaded through another (was IR-11).
- **IS-3** A game can be created end to end through the real adapters: `CreateGame` gives both players generated names.
- **IS-4** The bot-turn scheduler is the background one: scheduling a turn from a request scope runs `PlayBotTurn` after that request has ended.
- **IS-5** With a key configured, Normal resolves to the Gemini strategy and Hard still resolves to Minimax: exactly one strategy per difficulty (no setup error from BotStrategyResolver BR-3).

## Gemini settings (section `Gemini`, from `Gemini__…` entries in `.env`)

- **IS-6** `Gemini:ApiKey`, `Gemini:BaseUrl`, `Gemini:Model` and `Gemini:TimeoutSeconds` from configuration are the ones used: the request goes to that base URL with that model and key.
- **IS-7** A missing key, or no `Gemini` section at all, does not stop startup: the container builds, Normal is unavailable, Hard games work (R9).
- **IS-8** Settings that cannot work are a setup error at startup: `BaseUrl` not an absolute http(s) URL, a blank `Model`, or `TimeoutSeconds` not above 0.
- **IS-9** Only `GeminiOptions.TimeoutSeconds` limits a Gemini call: the HttpClient's own timeout (100 s by default) never cuts in first, so a slow reply is always reported as "timeout" (GM-11) rather than as an unexpected error.
  *Not observable from outside without a 100-second test; checked by review (the client's timeout is set to infinite).*

## Deliberately not required

- Loading the `.env` file: that is the composition root's job (Api `Program.cs`, step 5). Infrastructure only reads the configuration it is given.
- Registering `IGameNotifier`: its implementation is SignalR and lives in Api (step 5).
- Retry handlers or resilience pipelines on the HttpClient: retries belong to PlayBotTurn (PB-10 – PB-14).
