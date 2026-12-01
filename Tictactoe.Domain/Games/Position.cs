namespace Tictactoe.Domain.Games;

/// <summary>
/// A cell address. Plain data with no validation: whether it is on the board
/// is decided by the board, which is the only thing that knows its size.
/// </summary>
public readonly record struct Position(int Row, int Col);
