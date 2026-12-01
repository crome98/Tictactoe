namespace Tictactoe.Domain.Games;

/// <summary>
/// The choices fixed when a game is created. The only ways to build one are
/// <see cref="VsFriend"/> and <see cref="VsBot"/>, so a difficulty without a bot,
/// or a bot without a difficulty, cannot exist.
/// </summary>
public sealed record GameSettings
{
    public GameMode Mode { get; }
    public Difficulty? Difficulty { get; }

    private GameSettings(GameMode mode, Difficulty? difficulty)
    {
        Mode = mode;
        Difficulty = difficulty;
    }

    public static GameSettings VsFriend() => new(GameMode.VsFriend, null);

    public static GameSettings VsBot(Difficulty difficulty) => new(GameMode.VsBot, difficulty);
}
