namespace Tictactoe.Domain.Games;

/// <summary>A player's identity. A distinct type so a player ID can't be passed where a game ID is expected.</summary>
public readonly record struct PlayerId(Guid Value)
{
    public static PlayerId New() => new(Guid.NewGuid());

    public override string ToString() => Value.ToString();
}
