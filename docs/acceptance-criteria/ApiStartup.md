# Api startup (composition root) — acceptance criteria

**Status:** agreed (2026-11-29)
**Requirements:** A1 (Api is the composition root), A4 (`AddApplicationServices`, `AddInfrastructureServices`, `AddWebServices`), A5 (settings from a git-ignored `.env`), R9
**Tested in:** `Tictactoe.Api.FunctionalTests` (`WebApplicationFactory<Program>`, content root in a temporary folder). **Only AP-2 has a test** (decided 2026-11-29): it is the one piece of custom wiring nothing else covers, and a broken `.env` load fails silently. The other criteria are checked by review; the endpoint tests start the real composition root anyway.

## Starting up

- **AP-1** The app starts with no `.env` file and no Gemini key. Normal is unavailable, Hard is available (R9).
  *Review: also covered by IS-7 and, over HTTP, by the endpoint tests.*
- **AP-2** Values in a `.env` file in the content root are read as configuration, using .NET's double-underscore names: `Gemini__ApiKey=…` becomes `Gemini:ApiKey`. With a key in `.env`, Normal is available.
- **AP-3** A real environment variable wins over the same name in `.env` (so a server or CI can override the file without editing it).
  *Review: environment variables are registered after the `.env` source.*
- **AP-4** The `Bot` section (`Bot__MaxAttempts`, `Bot__RetryBaseDelayMs`, `Bot__RetryJitter`, from `.env`, environment or appsettings) sets the bot options; without it the defaults apply (3 attempts, 500 ms, 0.2).
  *Review: one `Get<BotOptions>()` line.*
- **AP-5** Settings that cannot work stop startup with an error naming the setting (the checks of AS-5 and IS-8), and the error never shows the API key.
  *Review: the checks themselves are tested by AS-5 and IS-8.*

## Template clean-up and tooling

- **AP-6** The template's `/weatherforecast` endpoint is gone (`404`).
  *Review.*
- **AP-7** In Development, the OpenAPI document is served at `/openapi/v1.json` (NSwag uses it in step 6).
  *Review (framework feature).*
- **AP-8** The build has no known-vulnerability warning (NU1903 for `Microsoft.OpenApi` 2.0.0 is fixed).
  *Checked by the build output, not by a test.*

## Files

- **AP-9** `.env.example` is committed and lists every setting with a safe placeholder (`Gemini__ApiKey=` empty, `Gemini__Model=gemini-3.5-flash-lite`, …). `.env` is listed in `.gitignore` and never committed.
  *Checked by review. The folder is not a git repository yet; the `.gitignore` is added now so it is ready.*

## Deliberately not required

- Game endpoints, error mapping and SignalR: the next slices of step 5.
- HTTPS certificates or deployment settings.
