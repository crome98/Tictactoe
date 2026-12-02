using Tictactoe.Domain.Games;

namespace Tictactoe.Domain.UnitTests.Games;

public class BoardTests
{
    private static Board Place(params (int Row, int Col, Marker Marker)[] moves) =>
        moves.Aggregate(Board.Empty, (board, m) => board.With(new Position(m.Row, m.Col), m.Marker));

    [Fact]
    public void Empty_board_has_nine_empty_cells_and_no_winner()
    {
        var board = Board.Empty;

        Assert.Equal(9, board.EmptyPositions().Count);
        Assert.False(board.IsFull());
        Assert.False(board.HasWinningLine(Marker.X));
        Assert.False(board.HasWinningLine(Marker.O));
    }

    [Fact]
    public void Placing_a_marker_shows_it_on_the_new_board()
    {
        var board = Board.Empty.With(new Position(1, 2), Marker.X);

        Assert.Equal(Marker.X, board.CellAt(new Position(1, 2)));
        Assert.True(board.IsOccupied(new Position(1, 2)));
        Assert.DoesNotContain(new Position(1, 2), board.EmptyPositions());
    }

    [Fact]
    public void Placing_a_marker_leaves_the_original_board_unchanged()
    {
        var original = Board.Empty;

        original.With(new Position(0, 0), Marker.X);

        Assert.False(original.IsOccupied(new Position(0, 0)));
        Assert.Equal(9, original.EmptyPositions().Count);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(2, 2)]
    [InlineData(1, 0)]
    public void Positions_inside_the_grid_are_on_the_board(int row, int col)
    {
        Assert.True(Board.Empty.Contains(new Position(row, col)));
    }

    [Theory]
    [InlineData(3, 0)]
    [InlineData(0, 3)]
    [InlineData(-1, 1)]
    [InlineData(1, -1)]
    [InlineData(5, 7)]
    public void Positions_outside_the_grid_are_not_on_the_board(int row, int col)
    {
        Assert.False(Board.Empty.Contains(new Position(row, col)));
    }

    [Fact]
    public void Placing_on_a_taken_cell_is_refused()
    {
        var board = Board.Empty.With(new Position(0, 0), Marker.X);

        Assert.Throws<InvalidOperationException>(() => board.With(new Position(0, 0), Marker.O));
    }

    [Fact]
    public void Placing_None_is_refused()
    {
        Assert.Throws<ArgumentException>(() => Board.Empty.With(new Position(0, 0), Marker.None));
    }

    [Fact]
    public void Reading_or_placing_off_the_board_is_refused()
    {
        var offBoard = new Position(3, 3);

        Assert.Throws<ArgumentOutOfRangeException>(() => Board.Empty.CellAt(offBoard));
        Assert.Throws<ArgumentOutOfRangeException>(() => Board.Empty.IsOccupied(offBoard));
        Assert.Throws<ArgumentOutOfRangeException>(() => Board.Empty.With(offBoard, Marker.X));
    }

    public static TheoryData<int[]> AllLines => new()
    {
        new[] { 0, 0, 0, 1, 0, 2 }, // row 0
        new[] { 1, 0, 1, 1, 1, 2 }, // row 1
        new[] { 2, 0, 2, 1, 2, 2 }, // row 2
        new[] { 0, 0, 1, 0, 2, 0 }, // column 0
        new[] { 0, 1, 1, 1, 2, 1 }, // column 1
        new[] { 0, 2, 1, 2, 2, 2 }, // column 2
        new[] { 0, 0, 1, 1, 2, 2 }, // main diagonal
        new[] { 0, 2, 1, 1, 2, 0 }, // anti-diagonal
    };

    [Theory]
    [MemberData(nameof(AllLines))]
    public void Three_of_the_same_marker_in_a_line_is_a_line(int[] cells)
    {
        var board = Place(
            (cells[0], cells[1], Marker.O),
            (cells[2], cells[3], Marker.O),
            (cells[4], cells[5], Marker.O));

        Assert.True(board.HasWinningLine(Marker.O));
        Assert.False(board.HasWinningLine(Marker.X));
    }

    [Fact]
    public void A_line_with_mixed_markers_is_not_a_line()
    {
        var board = Place((0, 0, Marker.X), (0, 1, Marker.O), (0, 2, Marker.X));

        Assert.False(board.HasWinningLine(Marker.X));
        Assert.False(board.HasWinningLine(Marker.O));
    }

    [Fact]
    public void Empty_cells_never_count_as_a_line()
    {
        Assert.False(Board.Empty.HasWinningLine(Marker.None));
    }

    [Fact]
    public void Board_with_every_cell_taken_is_full()
    {
        // X O X / X O O / O X X : full, no winner
        var board = Place(
            (0, 0, Marker.X), (0, 1, Marker.O), (0, 2, Marker.X),
            (1, 0, Marker.X), (1, 1, Marker.O), (1, 2, Marker.O),
            (2, 0, Marker.O), (2, 1, Marker.X), (2, 2, Marker.X));

        Assert.True(board.IsFull());
        Assert.Empty(board.EmptyPositions());
        Assert.False(board.HasWinningLine(Marker.X));
        Assert.False(board.HasWinningLine(Marker.O));
    }

    [Fact]
    public void Boards_with_the_same_cells_are_equal()
    {
        var a = Place((0, 0, Marker.X), (1, 1, Marker.O));
        var b = Place((1, 1, Marker.O), (0, 0, Marker.X));

        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
    }

    [Fact]
    public void Boards_with_different_cells_are_not_equal()
    {
        Assert.NotEqual(Board.Empty, Board.Empty.With(new Position(0, 0), Marker.X));
    }
}
