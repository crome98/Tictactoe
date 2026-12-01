using Tictactoe.Domain.Games;

namespace Tictactoe.Application.Common.Interfaces;

/// <summary>How the bot chooses a move at one difficulty (Normal = Gemini, Hard = Minimax).</summary>
public interface IBotStrategy
{
    Difficulty Difficulty { get; }

    /// <summary>Whether this strategy can be used right now (e.g. Gemini needs an API key).</summary>
    Task<bool> IsAvailableAsync(CancellationToken cancellationToken = default);

    Task<BotMoveResult> ChooseMoveAsync(BotTurnContext context, CancellationToken cancellationToken = default);
}

/// <summary>Picks the strategy for a difficulty.</summary>
public interface IBotStrategyResolver
{
    IBotStrategy Resolve(Difficulty difficulty);
}

/// <summary>Everything a strategy needs to choose a move. Plain data, so each request is stateless.</summary>
public sealed record BotTurnContext(
    Board Board,
    Marker BotMarker,
    IReadOnlyList<Position> LegalMoves,
    IReadOnlyList<RejectedAttempt> PreviousRejections);

/// <summary>A move the rules refused earlier in this turn, so the strategy can correct itself.</summary>
public sealed record RejectedAttempt(Position Position, MoveRejection Reason);

/// <summary>
/// A chosen move, or why no move could be chosen (timeout, outage, unreadable reply).
/// A failure with <see cref="CanRetry"/> = false (e.g. a missing or invalid API key) is not worth asking again.
/// </summary>
public sealed record BotMoveResult
{
    public Position? Position { get; }
    public string? FailureReason { get; }
    public bool CanRetry { get; }
    public bool Succeeded => Position is not null;

    private BotMoveResult(Position? position, string? failureReason, bool canRetry)
    {
        Position = position;
        FailureReason = failureReason;
        CanRetry = canRetry;
    }

    public static BotMoveResult Success(Position position) => new(position, null, canRetry: false);

    public static BotMoveResult Failed(string reason, bool canRetry = true) => new(null, reason, canRetry);
}
