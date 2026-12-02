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

    public bool HasWinningLine(Marker marker) => CompletedLines(marker).Any();

    /// <summary>
    /// The cells of every line this marker has completed, each cell once, row by row.
    /// More than one line is possible when a single move completes two at once.
    /// </summary>
    public IReadOnlyList<Position> WinningPositions(Marker marker) =>
        CompletedLines(marker)
            .SelectMany(line => line)
            .Distinct()
            .OrderBy(at => at.Row * Size + at.Col)
            .ToList();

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

    private IEnumerable<IReadOnlyList<Position>> CompletedLines(Marker marker) =>
        marker == Marker.None
            ? []
            : Lines.Where(line => line.All(at => _cells[at.Row, at.Col] == marker));

    /// <summary>Every row, every column and both diagonals.</summary>
    private static readonly IReadOnlyList<IReadOnlyList<Position>> Lines = BuildLines();

    private static IReadOnlyList<IReadOnlyList<Position>> BuildLines()
    {
        var steps = Enumerable.Range(0, Size).ToList();
        var lines = new List<IReadOnlyList<Position>>();
        lines.AddRange(steps.Select(row => (IReadOnlyList<Position>)steps.Select(col => new Position(row, col)).ToList()));
        lines.AddRange(steps.Select(col => (IReadOnlyList<Position>)steps.Select(row => new Position(row, col)).ToList()));
        lines.Add(steps.Select(i => new Position(i, i)).ToList());
        lines.Add(steps.Select(i => new Position(i, Size - 1 - i)).ToList());
        return lines;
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
