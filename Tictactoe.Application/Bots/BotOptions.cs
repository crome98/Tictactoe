namespace Tictactoe.Application.Bots;

/// <summary>Bot settings, bound from the "Bot" configuration section.</summary>
public sealed class BotOptions
{
    public const string SectionName = "Bot";

    /// <summary>How many attempts the bot gets per turn before a random legal move is played (R8).</summary>
    public int MaxAttempts { get; init; } = 3;

    /// <summary>Wait before the 2nd attempt after a failure; it doubles after each further failure (PB-10).</summary>
    public int RetryBaseDelayMs { get; init; } = 500;

    /// <summary>Random extra on each wait, as a fraction of it (0.2 = up to 20% longer), so retries do not line up.</summary>
    public double RetryJitter { get; init; } = 0.2;
}
