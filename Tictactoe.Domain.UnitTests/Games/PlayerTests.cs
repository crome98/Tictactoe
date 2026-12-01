using Tictactoe.Domain.Games;

namespace Tictactoe.Domain.UnitTests.Games;

public class PlayerTests
{
    [Fact]
    public void A_new_player_keeps_name_marker_and_kind()
    {
        var player = Player.Create("Nova Fox", Marker.X, PlayerKind.Human);

        Assert.Equal("Nova Fox", player.DisplayName);
        Assert.Equal(Marker.X, player.Marker);
        Assert.Equal(PlayerKind.Human, player.Kind);
    }

    [Fact]
    public void Surrounding_spaces_are_removed_from_the_name()
    {
        var player = Player.Create("  Unit Kestrel ", Marker.O, PlayerKind.Bot);

        Assert.Equal("Unit Kestrel", player.DisplayName);
    }

    [Fact]
    public void Two_players_with_the_same_details_are_different_players()
    {
        var first = Player.Create("Nova Fox", Marker.X, PlayerKind.Human);
        var second = Player.Create("Nova Fox", Marker.X, PlayerKind.Human);

        Assert.NotEqual(first.Id, second.Id);
        Assert.NotEqual(first, second);
    }

    [Fact]
    public void A_player_is_equal_to_itself()
    {
        var player = Player.Create("Nova Fox", Marker.X, PlayerKind.Human);

        Assert.Equal(player, player);
    }

    [Fact]
    public void A_player_needs_X_or_O()
    {
        Assert.Throws<ArgumentException>(() => Player.Create("Nova Fox", Marker.None, PlayerKind.Human));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void A_player_needs_a_display_name(string name)
    {
        Assert.Throws<ArgumentException>(() => Player.Create(name, Marker.X, PlayerKind.Human));
    }
}
