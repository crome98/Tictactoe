using System.Collections.Concurrent;
using Tictactoe.Application.Bots;
using Tictactoe.Application.Common.Interfaces;
using Tictactoe.Domain.Games;

namespace Tictactoe.Infrastructure.IntegrationTests.Mocks;

/// <summary>
/// Stands in for PlayBotTurn (registered scoped). Each instance is one turn's scoped service.
/// What a turn does is set per game on the shared <see cref="BotTurnLog"/>.
/// </summary>
public sealed class MockPlayBotTurn(BotTurnLog log) : IUseCase<PlayBotTurnRequest>, IDisposable
{
    public async Task ExecuteAsync(PlayBotTurnRequest request, CancellationToken cancellationToken = default)
    {
        log.Started.Enqueue((request.GameId, this));
        if (log.Behaviours.TryGetValue(request.GameId, out var behaviour))
            await behaviour();
        log.Finished.Enqueue(request.GameId);
    }

    public bool Disposed { get; private set; }

    public void Dispose() => Disposed = true;
}

/// <summary>Shared record of what the mock turns did (registered singleton).</summary>
public sealed class BotTurnLog
{
    public ConcurrentDictionary<GameId, Func<Task>> Behaviours { get; } = new();
    public ConcurrentQueue<(GameId Id, MockPlayBotTurn Turn)> Started { get; } = new();
    public ConcurrentQueue<GameId> Finished { get; } = new();
}
