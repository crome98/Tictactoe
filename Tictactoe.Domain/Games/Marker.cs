namespace Tictactoe.Domain.Games;

/// <summary>What a cell holds. <see cref="None"/> marks an empty cell, so a new grid starts empty.</summary>
public enum Marker
{
    None = 0,
    X,
    O
}

public static class MarkerExtensions
{
    /// <summary>The other player's marker. <see cref="Marker.None"/> has no opponent.</summary>
    public static Marker Opponent(this Marker marker) => marker switch
    {
        Marker.X => Marker.O,
        Marker.O => Marker.X,
        _ => throw new ArgumentException("None has no opponent.", nameof(marker))
    };
}
