namespace Tictactoe.Domain.Games;

/// <summary>
/// Everything needed to rebuild a <see cref="Game"/> exactly as it was. Used by storage only:
/// repositories keep snapshots (immutable, so stored copies can't be changed by callers)
/// and increase <see cref="Version"/> on each successful update.
/// </summary>
public sealed record GameSnapshot(
    Guid Id,
    GameMode Mode,
    Difficulty? Difficulty,
    PlayerSnapshot PlayerX,
    PlayerSnapshot PlayerO,
    IReadOnlyList<Marker> Cells,
    Marker CurrentTurn,
    GameStatus Status,
    Guid? WinnerId,
    int Version);

public sealed record PlayerSnapshot(Guid Id, string DisplayName, Marker Marker, PlayerKind Kind);
