using Tictactoe.Application.Common.Interfaces;
using Tictactoe.Application.Games;

namespace Tictactoe.Application.UnitTests.Mocks;

/// <summary>Records every push.</summary>
public sealed class MockGameNotifier : IGameNotifier
{
    public List<(GameDto Game, bool UsedFallback)> Pushes { get; } = new();

    public Task GameUpdatedAsync(GameDto game, bool usedFallback, CancellationToken cancellationToken = default)
    {
        Pushes.Add((game, usedFallback));
        return Task.CompletedTask;
    }
}
