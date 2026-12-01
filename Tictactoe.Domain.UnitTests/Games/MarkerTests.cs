using Tictactoe.Domain.Games;

namespace Tictactoe.Domain.UnitTests.Games;

public class MarkerTests
{
    [Theory]
    [InlineData(Marker.X, Marker.O)]
    [InlineData(Marker.O, Marker.X)]
    public void Opponent_of_a_player_marker_is_the_other_marker(Marker marker, Marker expected)
    {
        Assert.Equal(expected, marker.Opponent());
    }

    [Fact]
    public void None_has_no_opponent()
    {
        Assert.Throws<ArgumentException>(() => Marker.None.Opponent());
    }

    [Fact]
    public void A_new_grid_of_markers_starts_empty()
    {
        var grid = new Marker[3, 3];

        Assert.All(grid.Cast<Marker>(), cell => Assert.Equal(Marker.None, cell));
    }
}
