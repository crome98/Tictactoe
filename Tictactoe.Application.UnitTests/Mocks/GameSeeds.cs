using Tictactoe.Domain.Games;

namespace Tictactoe.Application.UnitTests.Mocks;

/// <summary>Builds and stores games in a known state for tests.</summary>
public static class GameSeeds
{
    public static Game NewFriendGame() => Game.Create(
        GameSettings.VsFriend(),
        Player.Create("Nova Fox", Marker.X, PlayerKind.Human),
        Player.Create("Ember Lynx", Marker.O, PlayerKind.Human));

    public static Game NewBotGame(Difficulty difficulty = Difficulty.Hard) => Game.Create(
        GameSettings.VsBot(difficulty),
        Player.Create("Nova Fox", Marker.X, PlayerKind.Human),
        Player.Create("Unit Kestrel", Marker.O, PlayerKind.Bot));

    /// <summary>Plays the cells in turn order (X first) on the game in memory.</summary>
    public static Game Play(this Game game, params (int Row, int Col)[] moves)
    {
        foreach (var (row, col) in moves)
        {
            var result = game.MakeMove(game.CurrentPlayer().Id, new Position(row, col));
            if (!result.Accepted)
                throw new InvalidOperationException($"Seed move ({row}, {col}) was rejected: {result.Rejection}");
        }
        return game;
    }

    /// <summary>Stores a new game, then stores the given moves as one update.</summary>
    public static async Task<Game> SeedAsync(this MockGameRepository repository, Game game, params (int Row, int Col)[] moves)
    {
        await repository.CreateAsync(game);
        if (moves.Length == 0) return game;

        var loaded = (await repository.GetAsync(game.Id))!;
        loaded.Play(moves);
        await repository.UpdateAsync(loaded);
        return (await repository.GetAsync(game.Id))!;
    }
}
