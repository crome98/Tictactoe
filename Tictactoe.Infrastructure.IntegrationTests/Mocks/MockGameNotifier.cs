using System.Collections.Concurrent;
using Tictactoe.Application.Common.Interfaces;
using Tictactoe.Application.Games;

namespace Tictactoe.Infrastructure.IntegrationTests.Mocks;

/// <summary>Records every push (the real notifier is SignalR, in Api).</summary>
public sealed class MockGameNotifier : IGameNotifier
{
    public ConcurrentQueue<(GameDto Game, bool UsedFallback)> Pushes { get; } = new();

    public Task GameUpdatedAsync(GameDto game, bool usedFallback, CancellationToken cancellationToken = default)
    {
        Pushes.Enqueue((game, usedFallback));
        return Task.CompletedTask;
    }
}
