using Tictactoe.Domain.Games;

namespace Tictactoe.Domain.UnitTests.Games;

public class GameSettingsTests
{
    [Fact]
    public void VsFriend_has_no_difficulty()
    {
        var settings = GameSettings.VsFriend();

        Assert.Equal(GameMode.VsFriend, settings.Mode);
        Assert.Null(settings.Difficulty);
    }

    [Theory]
    [InlineData(Difficulty.Normal)]
    [InlineData(Difficulty.Hard)]
    public void VsBot_keeps_the_chosen_difficulty(Difficulty difficulty)
    {
        var settings = GameSettings.VsBot(difficulty);

        Assert.Equal(GameMode.VsBot, settings.Mode);
        Assert.Equal(difficulty, settings.Difficulty);
    }

    [Fact]
    public void Settings_with_the_same_choices_are_equal()
    {
        Assert.Equal(GameSettings.VsBot(Difficulty.Hard), GameSettings.VsBot(Difficulty.Hard));
        Assert.Equal(GameSettings.VsFriend(), GameSettings.VsFriend());
    }

    [Fact]
    public void Settings_with_different_choices_are_not_equal()
    {
        Assert.NotEqual(GameSettings.VsBot(Difficulty.Hard), GameSettings.VsBot(Difficulty.Normal));
        Assert.NotEqual(GameSettings.VsFriend(), GameSettings.VsBot(Difficulty.Normal));
    }
}
