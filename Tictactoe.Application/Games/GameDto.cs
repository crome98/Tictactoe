using Tictactoe.Domain.Games;

namespace Tictactoe.Application.Games;

/// <summary>A game's state as the outside world sees it.</summary>
public sealed record GameDto(
    Guid Id,
    GameMode Mode,
    Difficulty? Difficulty,
    PlayerDto PlayerX,
    PlayerDto PlayerO,
    IReadOnlyList<Marker> Cells,
    Marker CurrentTurn,
    GameStatus Status,
    Guid? WinnerId,
    IReadOnlyList<int>? WinningCells,
    bool IsBotTurn,
    int Version)
{
    public static GameDto From(Game game) => new(
        game.Id.Value,
        game.Settings.Mode,
        game.Settings.Difficulty,
        PlayerDto.From(game.PlayerX),
        PlayerDto.From(game.PlayerO),
        game.ToSnapshot().Cells,
        game.CurrentTurn,
        game.Status,
        game.Winner?.Id.Value,
        game.Winner is null ? null : game.WinningPositions.Select(at => at.Row * Board.Size + at.Col).ToList(),
        IsBotTurn: game.Status == GameStatus.InProgress && game.CurrentPlayer().Kind == PlayerKind.Bot,
        game.Version);
}

public sealed record PlayerDto(Guid Id, string DisplayName, Marker Marker, PlayerKind Kind)
{
    public static PlayerDto From(Player player) =>
        new(player.Id.Value, player.DisplayName, player.Marker, player.Kind);
}
