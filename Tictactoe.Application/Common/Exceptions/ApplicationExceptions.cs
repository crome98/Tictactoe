using Tictactoe.Domain.Games;

namespace Tictactoe.Application.Common.Exceptions;

/// <summary>No game exists with the given ID. API: 404.</summary>
public sealed class GameNotFoundException(GameId id)
    : Exception($"Game {id} was not found.")
{
    public GameId GameId { get; } = id;
}

/// <summary>The game changed between loading and saving. API: 409, and the UI reloads.</summary>
public sealed class GameConcurrencyException(GameId id)
    : Exception($"Game {id} was changed by someone else.")
{
    public GameId GameId { get; } = id;
}

/// <summary>The bot for the requested difficulty can't be used right now (R9). API: 503.</summary>
public sealed class BotUnavailableException(Difficulty difficulty)
    : Exception($"The {difficulty} bot is not available right now.")
{
    public Difficulty Difficulty { get; } = difficulty;
}

/// <summary>The request itself is invalid, e.g. VsBot without a difficulty. API: 400.</summary>
public sealed class InvalidRequestException(string message) : Exception(message);
