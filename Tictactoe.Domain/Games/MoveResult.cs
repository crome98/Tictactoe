namespace Tictactoe.Domain.Games;

/// <summary>Why the rules refused a move. Each value is a normal outcome, not an error.</summary>
public enum MoveRejection
{
    GameOver,
    NotYourTurn,
    OutOfBounds,
    CellOccupied
}

/// <summary>The outcome of <see cref="Game.MakeMove"/>: accepted, or rejected with a reason.</summary>
public sealed record MoveResult
{
    private static readonly MoveResult AcceptedResult = new(rejection: null);

    public MoveRejection? Rejection { get; }

    public bool Accepted => Rejection is null;

    private MoveResult(MoveRejection? rejection) => Rejection = rejection;

    public static MoveResult Accept() => AcceptedResult;

    public static MoveResult Reject(MoveRejection reason) => new(reason);
}
