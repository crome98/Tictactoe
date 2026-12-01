using Tictactoe.Application.Common.Exceptions;
using Tictactoe.Application.Common.Interfaces;
using Tictactoe.Domain.Games;

namespace Tictactoe.Application.UnitTests.Mocks;

/// <summary>Stores snapshots in memory and behaves like the real repository (copies, version checks).</summary>
public sealed class MockGameRepository : IGameRepository
{
    private readonly Dictionary<Guid, GameSnapshot> _games = new();

    public int Count => _games.Count;

    public Task<Game?> GetAsync(GameId id, CancellationToken cancellationToken = default) =>
        Task.FromResult(_games.TryGetValue(id.Value, out var s) ? Game.FromSnapshot(s) : null);

    public Task CreateAsync(Game game, CancellationToken cancellationToken = default)
    {
        if (!_games.TryAdd(game.Id.Value, game.ToSnapshot()))
            throw new InvalidOperationException($"Game {game.Id} already exists.");
        return Task.CompletedTask;
    }

    /// <summary>Runs just before the next update's version check, e.g. to simulate a concurrent change.</summary>
    public Action? BeforeNextUpdate { get; set; }

    /// <summary>Simulates someone else saving the game: the stored version moves on.</summary>
    public void ChangeBehindTheScenes(GameId id) =>
        _games[id.Value] = _games[id.Value] with { Version = _games[id.Value].Version + 1 };

    public Task UpdateAsync(Game game, CancellationToken cancellationToken = default)
    {
        var hook = BeforeNextUpdate;
        BeforeNextUpdate = null;
        hook?.Invoke();

        if (!_games.TryGetValue(game.Id.Value, out var stored))
            throw new GameNotFoundException(game.Id);
        if (stored.Version != game.Version)
            throw new GameConcurrencyException(game.Id);
        _games[game.Id.Value] = game.ToSnapshot() with { Version = game.Version + 1 };
        return Task.CompletedTask;
    }
}
