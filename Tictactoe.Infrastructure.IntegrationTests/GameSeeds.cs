using Tictactoe.Domain.Games;

namespace Tictactoe.Infrastructure.IntegrationTests;

/// <summary>Builds games in a known state for tests.</summary>
public static class GameSeeds
{
    public static Game NewBotGame() => Game.Create(
        GameSettings.VsBot(Difficulty.Hard),
        Player.Create("Nova Fox", Marker.X, PlayerKind.Human),
        Player.Create("Unit Kestrel", Marker.O, PlayerKind.Bot));

    public static Game NewFriendGame() => Game.Create(
        GameSettings.VsFriend(),
        Player.Create("Nova Fox", Marker.X, PlayerKind.Human),
        Player.Create("Ember Lynx", Marker.O, PlayerKind.Human));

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
}
