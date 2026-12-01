using Tictactoe.Application.Common.Interfaces;
using Tictactoe.Domain.Games;

namespace Tictactoe.Api.FunctionalTests.Mocks;

/// <summary>Stores games as snapshots; can be told to throw on load or on save, to reach the error mappings.</summary>
public sealed class MockGameRepository : IGameRepository
{
    private readonly Dictionary<GameId, GameSnapshot> _games = new();

    public Exception? ThrowOnGet { get; set; }
    public Exception? ThrowOnUpdate { get; set; }

    public Game Seed(Game game)
    {
        _games[game.Id] = game.ToSnapshot();
        return game;
    }

    public Task<Game?> GetAsync(GameId id, CancellationToken cancellationToken = default)
    {
        if (ThrowOnGet is not null) throw ThrowOnGet;
        return Task.FromResult(_games.TryGetValue(id, out var s) ? Game.FromSnapshot(s) : null);
    }

    public Task CreateAsync(Game game, CancellationToken cancellationToken = default)
    {
        _games[game.Id] = game.ToSnapshot();
        return Task.CompletedTask;
    }

    public Task UpdateAsync(Game game, CancellationToken cancellationToken = default)
    {
        if (ThrowOnUpdate is not null) throw ThrowOnUpdate;
        _games[game.Id] = game.ToSnapshot() with { Version = game.Version + 1 };
        return Task.CompletedTask;
    }

    public static Game NewFriendGame() => Game.Create(
        GameSettings.VsFriend(),
        Player.Create("Nova Fox", Marker.X, PlayerKind.Human),
        Player.Create("Ember Lynx", Marker.O, PlayerKind.Human));
}
