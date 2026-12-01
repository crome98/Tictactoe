namespace Tictactoe.Domain.Games;

/// <summary>
/// A participant in one game: display name, marker, human or bot. Not an account.
/// An entity: two players are the same player only if they have the same <see cref="Id"/>.
/// Nothing about a player changes after creation.
/// </summary>
public sealed class Player : IEquatable<Player>
{
    public PlayerId Id { get; }
    public string DisplayName { get; }
    public Marker Marker { get; }
    public PlayerKind Kind { get; }

    private Player(PlayerId id, string displayName, Marker marker, PlayerKind kind)
    {
        Id = id;
        DisplayName = displayName;
        Marker = marker;
        Kind = kind;
    }

    public static Player Create(string displayName, Marker marker, PlayerKind kind)
    {
        if (string.IsNullOrWhiteSpace(displayName))
            throw new ArgumentException("A player needs a display name.", nameof(displayName));
        if (marker == Marker.None)
            throw new ArgumentException("A player needs X or O.", nameof(marker));

        return new Player(PlayerId.New(), displayName.Trim(), marker, kind);
    }

    internal PlayerSnapshot ToSnapshot() => new(Id.Value, DisplayName, Marker, Kind);

    internal static Player FromSnapshot(PlayerSnapshot s) => new(new PlayerId(s.Id), s.DisplayName, s.Marker, s.Kind);

    public bool Equals(Player? other) => other is not null && Id == other.Id;

    public override bool Equals(object? obj) => Equals(obj as Player);

    public override int GetHashCode() => Id.GetHashCode();
}
