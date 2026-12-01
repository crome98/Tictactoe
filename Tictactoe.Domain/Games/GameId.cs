namespace Tictactoe.Domain.Games;

/// <summary>A game's identity. A distinct type so a game ID can't be passed where a player ID is expected.</summary>
public readonly record struct GameId(Guid Value)
{
    public static GameId New() => new(Guid.NewGuid());

    public override string ToString() => Value.ToString();
}
