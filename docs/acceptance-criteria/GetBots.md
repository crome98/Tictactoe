# GetBots — acceptance criteria

**Status:** agreed (2026-11-29)
**Requirements:** R9 (Normal unavailable without a Gemini key, shown before starting), R10 (two difficulties), U3 (start flow)
**Input:** none (`GetBotsRequest`)
**Output:** each difficulty with whether it can be played right now
**Why:** the start screen shows Normal as unavailable before the player presses Start, instead of failing with `503` after the countdown.

## Use case (Application)

- **BT-1** Returns one entry per difficulty, in the order Normal, Hard, each with `available` taken from that difficulty's bot strategy (`IsAvailableAsync`).
- **BT-2** When the Normal strategy is unavailable (no Gemini key), Normal is `available: false`; Hard is still `available: true`.
- **BT-3** It needs no game and changes nothing.

## HTTP (Api)

- **BA-1** `GET /api/bots` → `200` with `[{ "difficulty": "Normal", "available": false }, { "difficulty": "Hard", "available": true }]` (camelCase, string enums, GA-1).
- **BA-2** With a Gemini key configured, Normal is `available: true`.

## Deliberately not required

- A live check that Gemini answers (closed decision R9: the key decides; outages are covered by retries and the random fallback).
- Caching: the check reads settings only and makes no network call (GM-2).
