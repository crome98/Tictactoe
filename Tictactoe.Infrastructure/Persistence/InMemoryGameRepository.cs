using System.Collections.Concurrent;
using Tictactoe.Application.Common.Exceptions;
using Tictactoe.Application.Common.Interfaces;
using Tictactoe.Domain.Games;

namespace Tictactoe.Infrastructure.Persistence;

/// <summary>
/// Keeps games in memory as snapshots, so callers always get their own copies.
/// Registered as a singleton: it is the storage. Acceptance criteria: docs/acceptance-criteria/InMemoryGameRepository.md.
/// </summary>
/// <remarks>
/// Locking is per game: each entry carries its own lock, so work on one game never waits for another.
/// The lock is held only for the version check and the store, never while waiting on anything.
/// Games are never removed. If removal is added, an update must not be able to save into an entry
/// that was removed after it was looked up.
/// </remarks>
internal sealed class InMemoryGameRepository : IGameRepository
{
    private readonly ConcurrentDictionary<GameId, Entry> _games = new();

    public Task<Game?> GetAsync(GameId id, CancellationToken cancellationToken = default)
    {
        if (!_games.TryGetValue(id, out var entry))
            return Task.FromResult<Game?>(null);

        GameSnapshot snapshot;
        lock (entry.Gate)
            snapshot = entry.Snapshot;

        return Task.FromResult<Game?>(Game.FromSnapshot(snapshot));
    }

    public Task CreateAsync(Game game, CancellationToken cancellationToken = default)
    {
        if (!_games.TryAdd(game.Id, new Entry(game.ToSnapshot())))
            throw new InvalidOperationException($"Game {game.Id} already exists.");

        return Task.CompletedTask;
    }

    public Task UpdateAsync(Game game, CancellationToken cancellationToken = default)
    {
        if (!_games.TryGetValue(game.Id, out var entry))
            throw new GameNotFoundException(game.Id);

        var snapshot = game.ToSnapshot() with { Version = game.Version + 1 };
        lock (entry.Gate)
        {
            if (entry.Snapshot.Version != game.Version)
                throw new GameConcurrencyException(game.Id);

            entry.Snapshot = snapshot;
        }
        return Task.CompletedTask;
    }

    /// <summary>One stored game and the lock that guards it.</summary>
    private sealed class Entry(GameSnapshot snapshot)
    {
        public Lock Gate { get; } = new();
        public GameSnapshot Snapshot { get; set; } = snapshot;
    }
}
