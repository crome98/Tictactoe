using Tictactoe.Domain.Games;

namespace Tictactoe.Application.Common.Interfaces;

/// <summary>Stores whole <see cref="Game"/> aggregates. One repository per aggregate.</summary>
public interface IGameRepository
{
    /// <summary>The game with this ID, or null if there is none.</summary>
    Task<Game?> GetAsync(GameId id, CancellationToken cancellationToken = default);

    /// <summary>Stores a new game. Fails if a game with the same ID already exists.</summary>
    Task CreateAsync(Game game, CancellationToken cancellationToken = default);

    /// <summary>
    /// Stores a changed game that was loaded from this repository (load → change → save), with version + 1.
    /// Throws <see cref="Exceptions.GameConcurrencyException"/> if the stored version differs from the version
    /// the game was loaded with, and <see cref="Exceptions.GameNotFoundException"/> if the game is not stored
    /// (it is never created by an update).
    /// </summary>
    Task UpdateAsync(Game game, CancellationToken cancellationToken = default);
}
