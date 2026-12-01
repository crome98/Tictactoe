using Tictactoe.Application.Common.Interfaces;
using Tictactoe.Domain.Games;

namespace Tictactoe.Application.Bots;

/// <summary>
/// Picks the registered strategy for a difficulty (Hard = Minimax from Application, Normal = Gemini from Infrastructure).
/// Acceptance criteria: docs/acceptance-criteria/BotStrategyResolver.md.
/// </summary>
internal sealed class BotStrategyResolver : IBotStrategyResolver
{
    private readonly Dictionary<Difficulty, IBotStrategy> _byDifficulty = new();

    public BotStrategyResolver(IEnumerable<IBotStrategy> strategies)
    {
        foreach (var strategy in strategies)
        {
            if (!_byDifficulty.TryAdd(strategy.Difficulty, strategy))
                throw new InvalidOperationException(
                    $"More than one bot strategy is registered for difficulty {strategy.Difficulty}.");
        }
    }

    public IBotStrategy Resolve(Difficulty difficulty) =>
        _byDifficulty.TryGetValue(difficulty, out var strategy)
            ? strategy
            : throw new InvalidOperationException($"No bot strategy is registered for difficulty {difficulty}.");
}
