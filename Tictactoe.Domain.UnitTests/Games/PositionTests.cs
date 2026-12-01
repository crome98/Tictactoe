using Tictactoe.Domain.Games;

namespace Tictactoe.Domain.UnitTests.Games;

public class PositionTests
{
    [Fact]
    public void Positions_with_the_same_row_and_column_are_the_same_cell()
    {
        Assert.Equal(new Position(1, 2), new Position(1, 2));
    }

    [Fact]
    public void Positions_with_different_coordinates_are_different_cells()
    {
        Assert.NotEqual(new Position(1, 2), new Position(2, 1));
    }

    [Fact]
    public void Any_coordinates_can_be_expressed_even_off_the_board()
    {
        var position = new Position(5, -1);

        Assert.Equal(5, position.Row);
        Assert.Equal(-1, position.Col);
    }
}
