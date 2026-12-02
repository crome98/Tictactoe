using Tictactoe.Application.Common.Interfaces;
using Tictactoe.Domain.Games;

namespace Tictactoe.Application.Bots;

/// <summary>
/// The Hard bot: perfect play by searching every continuation (Minimax).
/// For each empty cell it plays the move on a copy of the board, then explores every possible
/// reply and answer until each line of play ends. Endings are scored from the bot's side
/// (win = 10 − moves, draw = 0, loss = moves − 10) and passed back up the tree: on the bot's
/// turns the highest score is taken, on the opponent's turns the lowest, because the opponent
/// is assumed to play its best. The cell with the highest score is played.
/// Full explanation and acceptance criteria: docs/acceptance-criteria/MinimaxBotStrategy.md.
/// </summary>
internal sealed class MinimaxBotStrategy : IBotStrategy
{
    private const int WinScore = 10;

    public Difficulty Difficulty => Difficulty.Hard;

    public Task<bool> IsAvailableAsync(CancellationToken cancellationToken = default) => Task.FromResult(true);

    public Task<BotMoveResult> ChooseMoveAsync(BotTurnContext context, CancellationToken cancellationToken = default)
    {
        var me = context.BotMarker;
        var empty = context.Board.EmptyPositions();
        if (empty.Count == 0)
            return Task.FromResult(BotMoveResult.Failed("The board has no empty cells."));

        var best = empty[0];
        var bestScore = int.MinValue;
        foreach (var cell in empty)
        {
            var score = Score(context.Board.With(cell, me), justMoved: me, me, depth: 1);
            if (score > bestScore)
            {
                bestScore = score;
                best = cell;
            }
        }

        return Task.FromResult(BotMoveResult.Success(best));
    }

    /// <summary>
    /// The value of <paramref name="board"/> for <paramref name="me"/>, with perfect play from both sides.
    /// Wins count more the sooner they happen, losses less the later they happen.
    /// </summary>
    private static int Score(Board board, Marker justMoved, Marker me, int depth)
    {
        if (board.HasWinningLine(justMoved))
            return justMoved == me ? WinScore - depth : depth - WinScore;
        if (board.IsFull())
            return 0;

        var toMove = justMoved.Opponent();
        var scores = board.EmptyPositions().Select(cell => Score(board.With(cell, toMove), toMove, me, depth + 1));
        return toMove == me ? scores.Max() : scores.Min();
    }
}
