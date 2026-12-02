namespace Tictactoe.Domain.Games;

/// <summary>
/// The aggregate root: the only way to change a game. It enforces the rules on every change
/// and leaves the game valid or refuses the change.
/// </summary>
public sealed class Game
{
    public GameId Id { get; }
    public GameSettings Settings { get; }
    public Player PlayerX { get; }
    public Player PlayerO { get; }
    public Board Board { get; private set; }
    public Marker CurrentTurn { get; private set; }
    public GameStatus Status { get; private set; }

    /// <summary>The player who won. Set only when <see cref="Status"/> is <see cref="GameStatus.Won"/>.</summary>
    public Player? Winner { get; private set; }

    /// <summary>The version this game was loaded with. Owned by the repository, which increases it on each update.</summary>
    public int Version { get; }

    private Game(
        GameId id, GameSettings settings, Player playerX, Player playerO,
        Board board, Marker currentTurn, GameStatus status, Player? winner, int version)
    {
        Id = id;
        Settings = settings;
        PlayerX = playerX;
        PlayerO = playerO;
        Board = board;
        CurrentTurn = currentTurn;
        Status = status;
        Winner = winner;
        Version = version;
    }

    /// <summary>
    /// Starts a new game. Player X moves first. In VsBot, X is the human and O is the bot;
    /// in VsFriend both are human. Anything else is a bug and throws.
    /// </summary>
    public static Game Create(GameSettings settings, Player playerX, Player playerO)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(playerX);
        ArgumentNullException.ThrowIfNull(playerO);

        if (playerX.Marker != Marker.X)
            throw new ArgumentException("Player X must play X.", nameof(playerX));
        if (playerO.Marker != Marker.O)
            throw new ArgumentException("Player O must play O.", nameof(playerO));
        if (playerX.Kind != PlayerKind.Human)
            throw new ArgumentException("Player X is always human.", nameof(playerX));

        var expectedO = settings.Mode == GameMode.VsBot ? PlayerKind.Bot : PlayerKind.Human;
        if (playerO.Kind != expectedO)
            throw new ArgumentException($"In {settings.Mode}, player O must be {expectedO}.", nameof(playerO));

        return new Game(GameId.New(), settings, playerX, playerO,
            Board.Empty, Marker.X, GameStatus.InProgress, winner: null, version: 0);
    }

    /// <summary>
    /// The cells of every line the winner completed; empty while there is no winner.
    /// Derived from the board each time, never stored.
    /// </summary>
    public IReadOnlyList<Position> WinningPositions =>
        Winner is null ? [] : Board.WinningPositions(Winner.Marker);

    public Player CurrentPlayer() => CurrentTurn == Marker.X ? PlayerX : PlayerO;

    /// <summary>The empty cells while the game is in progress; none once it is over.</summary>
    public IReadOnlyList<Position> LegalMoves() =>
        Status == GameStatus.InProgress ? Board.EmptyPositions() : [];

    /// <summary>
    /// Plays a move for <paramref name="by"/>. Every check runs before anything changes,
    /// so a rejected move leaves the game untouched.
    /// </summary>
    public MoveResult MakeMove(PlayerId by, Position at)
    {
        if (Status != GameStatus.InProgress) return MoveResult.Reject(MoveRejection.GameOver);
        if (by != CurrentPlayer().Id) return MoveResult.Reject(MoveRejection.NotYourTurn);
        if (!Board.Contains(at)) return MoveResult.Reject(MoveRejection.OutOfBounds);
        if (Board.IsOccupied(at)) return MoveResult.Reject(MoveRejection.CellOccupied);

        var mover = CurrentPlayer();
        Board = Board.With(at, mover.Marker);

        if (Board.HasWinningLine(mover.Marker))
        {
            Status = GameStatus.Won;
            Winner = mover;
        }
        else if (Board.IsFull())
        {
            Status = GameStatus.Draw;
        }
        else
        {
            CurrentTurn = CurrentTurn.Opponent();
        }

        return MoveResult.Accept();
    }

    /// <summary>Clears the board for a new round. Allowed at any time. Players, markers and settings stay.</summary>
    public void Restart()
    {
        Board = Board.Empty;
        CurrentTurn = Marker.X;
        Status = GameStatus.InProgress;
        Winner = null;
    }

    public GameSnapshot ToSnapshot() => new(
        Id.Value,
        Settings.Mode,
        Settings.Difficulty,
        PlayerX.ToSnapshot(),
        PlayerO.ToSnapshot(),
        Board.ToCells(),
        CurrentTurn,
        Status,
        Winner?.Id.Value,
        Version);

    public static Game FromSnapshot(GameSnapshot s)
    {
        ArgumentNullException.ThrowIfNull(s);

        var settings = s.Mode == GameMode.VsBot
            ? GameSettings.VsBot(s.Difficulty ?? throw new ArgumentException("A VsBot game needs a difficulty.", nameof(s)))
            : GameSettings.VsFriend();
        var playerX = Player.FromSnapshot(s.PlayerX);
        var playerO = Player.FromSnapshot(s.PlayerO);
        Player? winner = s.WinnerId is null ? null
            : s.WinnerId == playerX.Id.Value ? playerX
            : s.WinnerId == playerO.Id.Value ? playerO
            : throw new ArgumentException("The winner must be one of the players.", nameof(s));

        return new Game(new GameId(s.Id), settings, playerX, playerO,
            Board.FromCells(s.Cells), s.CurrentTurn, s.Status, winner, s.Version);
    }
}
