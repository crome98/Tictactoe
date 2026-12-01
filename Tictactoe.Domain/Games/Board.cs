namespace Tictactoe.Domain.Games;

/// <summary>
/// The 3×3 grid. Immutable: <see cref="With"/> returns a new board and never changes this one,
/// so anyone may read a board safely. Two boards with the same cells are equal.
/// </summary>
/// <remarks>
/// Methods that take a <see cref="Position"/> throw for off-board positions, and <see cref="With"/>
/// throws for a taken cell or <see cref="Marker.None"/>. <c>Game</c> checks these first and returns
/// a rejection, so reaching the board with such input is a bug.
/// </remarks>
public sealed class Board : IEquatable<Board>
{
    public const int Size = 3;

    private readonly Marker[,] _cells;

    private Board(Marker[,] cells) => _cells = cells;

    public static Board Empty { get; } = new(new Marker[Size, Size]);

    public bool Contains(Position at) =>
        at.Row is >= 0 and < Size && at.Col is >= 0 and < Size;

    public Marker CellAt(Position at)
    {
        EnsureOnBoard(at);
        return _cells[at.Row, at.Col];
    }

    public bool IsOccupied(Position at) => CellAt(at) != Marker.None;

    public Board With(Position at, Marker marker)
    {
        if (marker == Marker.None)
            throw new ArgumentException("Only X or O can be placed.", nameof(marker));
        if (IsOccupied(at))
            throw new InvalidOperationException($"Cell ({at.Row}, {at.Col}) is already taken.");

        var cells = (Marker[,])_cells.Clone();
        cells[at.Row, at.Col] = marker;
        return new Board(cells);
    }

    public bool HasLine(Marker marker)
    {
        if (marker == Marker.None) return false;

        for (var i = 0; i < Size; i++)
        {
            if (IsLine(marker, row: i, col: 0, dRow: 0, dCol: 1)) return true;   // row i
            if (IsLine(marker, row: 0, col: i, dRow: 1, dCol: 0)) return true;   // column i
        }

        return IsLine(marker, row: 0, col: 0, dRow: 1, dCol: 1)                 // main diagonal
            || IsLine(marker, row: 0, col: Size - 1, dRow: 1, dCol: -1);        // anti-diagonal
    }

    public bool IsFull() => EmptyPositions().Count == 0;

    public IReadOnlyList<Position> EmptyPositions()
    {
        var empty = new List<Position>();
        for (var row = 0; row < Size; row++)
            for (var col = 0; col < Size; col++)
                if (_cells[row, col] == Marker.None)
                    empty.Add(new Position(row, col));
        return empty;
    }

    /// <summary>All cells, row by row. For snapshots.</summary>
    internal Marker[] ToCells() => _cells.Cast<Marker>().ToArray();

    /// <summary>Rebuilds a board from <see cref="ToCells"/> output. For snapshots.</summary>
    internal static Board FromCells(IReadOnlyList<Marker> cells)
    {
        if (cells.Count != Size * Size)
            throw new ArgumentException($"A board has {Size * Size} cells.", nameof(cells));

        var grid = new Marker[Size, Size];
        for (var i = 0; i < cells.Count; i++)
            grid[i / Size, i % Size] = cells[i];
        return new Board(grid);
    }

    private bool IsLine(Marker marker, int row, int col, int dRow, int dCol)
    {
        for (var step = 0; step < Size; step++)
            if (_cells[row + step * dRow, col + step * dCol] != marker)
                return false;
        return true;
    }

    private void EnsureOnBoard(Position at)
    {
        if (!Contains(at))
            throw new ArgumentOutOfRangeException(nameof(at), at, $"Position is outside the {Size}×{Size} board.");
    }

    public bool Equals(Board? other) =>
        other is not null && _cells.Cast<Marker>().SequenceEqual(other._cells.Cast<Marker>());

    public override bool Equals(object? obj) => Equals(obj as Board);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var cell in _cells) hash.Add(cell);
        return hash.ToHashCode();
    }
}
