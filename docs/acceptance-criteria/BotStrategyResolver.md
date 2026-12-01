# BotStrategyResolver — acceptance criteria

**Status:** agreed (2026-11-29)
**Requirements:** R9, R10 (one strategy per difficulty)
**Input:** a difficulty
**Output:** the bot strategy registered for that difficulty

- **BR-1** Given strategies for Normal and Hard, asking for a difficulty returns the strategy for that difficulty.
- **BR-2** Asking for a difficulty that has no strategy is a setup error: it fails with a message naming the difficulty. This is a programming mistake, not a player error, so it is not mapped to a 4xx response.
- **BR-3** Two strategies for the same difficulty is a setup error, reported when the resolver is created (at startup), not when a game is played.
- **BR-4** An unavailable strategy (for example Gemini without an API key) is still returned. Deciding what to do about availability belongs to CreateGame (CG-4), not to the resolver.

*The resolver and `MinimaxBotStrategy` are `internal`; other projects see only `IBotStrategyResolver` / `IBotStrategy`.*
