# Client setup (Angular app skeleton) — acceptance criteria

**Status:** agreed (2026-12-02)
**Requirements:** A1 (Angular app in `Tictactoe.Api/ClientApp`, served by the Api), U1–U7 come in later slices
**Tested in:** `ClientApp` component tests (Vitest) and Playwright e2e against the real backend. This slice is wiring, so it has one smoke test at each level; the rest is checked by review or by the build.

## Project

- **CS-1** `Tictactoe.Api/ClientApp` is an Angular **22.3.0** app (standalone components, zoneless, strict TypeScript), created with `npx @angular/cli@22.3.0`. No SSR, no extra UI library (the Glacier theme is our own CSS, next slice).
  *Review.*
- **CS-1a** Every component uses `ChangeDetectionStrategy.OnPush`, and component state is held in signals (`signal`, `computed`, `input()`, `output()`), not in plain mutable fields or RxJS subjects. The CLI is configured so `ng generate component` adds OnPush by default.
  *Review.*
- **CS-1b** No `any` anywhere in our TypeScript (app code and tests): use real types, generics, or `unknown` narrowed with a type check. Enforced by the compiler (`strict`, so no implicit `any`) and by ESLint (`@typescript-eslint/no-explicit-any` as an error, `npm run lint` passes). The NSwag-generated client is the only file excluded from linting, since we never edit it.
  *Checked by `npm run lint` and the build.*
- **CS-1c** All styling lives in style files: each component has its own `.css` file (`styleUrl`), and shared theme rules live in global style files. Templates are separate `.html` files (`templateUrl`). Neither has inline styling: no `style="…"` attributes, no `[style.…]` / `[ngStyle]` bindings, no `styles: […]` or inline templates in the component decorator. State that changes the look is shown by toggling classes (`[class.winning]="…"`) styled in the `.css` file. The CLI is configured so `ng generate component` creates separate `.html` and `.css` files.
  *Review.*
- **CS-1d** Design tokens live in three global files, as CSS custom properties:
  - `src/styles/tokens.css` is the **source** and the only file with raw values: the Glacier palette (`--glacier-navy-900: #…`), the spacing scale (`--space-4: 1rem`), radii, font sizes, shadows, blur and durations.
  - `src/styles/themes/light.css` and `src/styles/themes/dark.css` each define the same set of **theme** tokens by referring to the source (`--color-surface: var(--glacier-ice-50)`), never with raw values. Light applies by default; dark applies when the OS prefers dark, and the toggle (later slice) can force either one (`data-theme="light"` / `"dark"` on the root element).
  - Component `.css` files only use tokens through `var(--…)`: colors through **theme** tokens (so every component follows the theme), sizes and spacing through the source scale. No color literals (`#…`, `rgb()`, `hsl()`, named colors other than `transparent`/`currentColor`/`inherit`) and no `px`/`rem`/`em` lengths. Plain `0` and non-token layout values (`%`, `fr`, `auto`) are allowed.
  *Checked by Stylelint (`npm run lint`): color literals and length units are disallowed everywhere except `tokens.css`; component styles may not use palette tokens (`--glacier-*`) directly.*
- **CS-2** `npm run build` in `ClientApp` succeeds with no errors and no warnings and writes the production build to `Tictactoe.Api/wwwroot` (git-ignored).
  *Checked by the build output.*

## Development

- **CS-3** `npm start` serves the app at `http://localhost:4200` and proxies `/api` and `/hubs` (with WebSockets) to the Api at `http://localhost:5231`, so the browser only talks to one origin and the Api needs no CORS.
  *Tested by CS-9 (the e2e run goes through the proxy; its smoke test also calls `/api/bots` through it).*

## Served by the Api

- **CS-4** When `wwwroot` holds a build, the Api serves it: `/` returns the app's `index.html`, and an unknown non-API path (e.g. `/game/123`) also returns `index.html` so the Angular router can handle it.
- **CS-4a** A file of the build is served as itself with its own content type (`/main-X.js`, `/styles-X.css`, `/favicon.ico`), never as `index.html`. A path that looks like a file (ends in `.ext`) but does not exist is a `404`, not the client app (otherwise the browser gets HTML where it expects a script). *Added 2026-12-02 after the first real run of the served build found the gap; tested in `Tictactoe.Api.FunctionalTests`.*
- **CS-4b** The Api never serves a file from outside the client build folder (`wwwroot`). A file that sits next to it (the content root: settings, `.env`, source files) is not reachable by its own name (`/secret.txt`) or by any path-traversal form: `/../secret.txt`, `/..\\secret.txt`, `/assets/../../secret.txt`, `/%2e%2e/secret.txt`, `/%2e%2e%2fsecret.txt`. Each gets a `404`, or at most the client app's `index.html` (the fallback), and the response never contains the file's content.
  *Tested in `Tictactoe.Api.FunctionalTests` with a secret file in the test's content root. The protection comes from ASP.NET Core's static files and the fallback being bound to `index.html`; the test keeps a future change from opening it up. Added 2026-12-02.*
- **CS-5** The fallback never hides the API: an unknown path under `/api/…` still gives the API's `404`, not `index.html`. `/hubs/…` is not caught either.
  *CS-4 and CS-5 are tested in `Tictactoe.Api.FunctionalTests` with a small `index.html` in the temporary content root's `wwwroot`.*
- **CS-6** Without a `wwwroot` build the Api still starts and the API works (the functional tests and `dotnet run` during development need no client build).
  *Review: covered by every existing functional test.*

## API client

- **CS-7** The TypeScript client for `/api/games` and `/api/bots` is generated by NSwag from the Api's OpenAPI document (`/openapi/v1.json`) by one npm script (`npm run api:generate`, needs the Api running). It uses NSwag's **Angular template**: an injectable `ApiClient` built on `HttpClient`, whose methods return RxJS `Observable`s, and request/response types as interfaces. It calls relative URLs (the document has no `servers` entry), so it works through the dev proxy and when the Api serves the build. The generated file is committed (so a client build needs no running Api) and is never edited by hand. `provideHttpClient` is set up in `app.config.ts`.
  *Review. Enums arrive as strings ("Normal", "VsBot"), matching the Api.*

## Tests

All client tests check behaviour the user can see, not implementation: they render a component (or open the page) and look at the DOM, click, type, and check what the user sees and which HTTP requests went out. They never read a component's fields or signals, call its private methods, or count calls on internal services.

- **CS-8** `npm test` runs the component tests once with Vitest (no browser window, no watch) and passes. Smoke test: the rendered app shows its heading "Tic-tac-toe".
- **CS-9** `npm run e2e` runs Playwright (Chromium only) against the real backend: it starts the Api (`dotnet run`, no Gemini key) and the Angular dev server, then opens the app. Smoke test: the page loads, its title is "Tic-tac-toe", and a request to `/api/bots` through the dev server answers `200`.
  *The e2e run never needs a Gemini key and never calls Gemini: with no key Normal is unavailable, and later e2e tests play Hard or Friend games only.*

## Deliberately not required

- Any screen content, theme, or SignalR use: the next slices (Glacier theme, start flow, playing, errors, reconnect).
- One command that builds the client as part of `dotnet build` / `dotnet publish`: building the client stays a separate `npm run build` for now.
- HTTPS, deployment, other browsers than Chromium.
