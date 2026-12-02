using Tictactoe.Application.Bots;
using Tictactoe.Application.Common.Interfaces;
using Tictactoe.Domain.Games;

namespace Tictactoe.Application.UnitTests.Bots;

/// <summary>docs/acceptance-criteria/MinimaxBotStrategy.md</summary>
public class MinimaxBotStrategyTests
{
    private readonly MinimaxBotStrategy _bot = new();

    /// <summary>Builds a board from three rows like "X.O" ('.' = empty).</summary>
    private static Board BoardOf(params string[] rows)
    {
        var board = Board.Empty;
        for (var r = 0; r < rows.Length; r++)
            for (var c = 0; c < rows[r].Length; c++)
                if (rows[r][c] is 'X' or 'O')
                    board = board.With(new Position(r, c), rows[r][c] == 'X' ? Marker.X : Marker.O);
        return board;
    }

    private async Task<Position> ChooseAsync(Board board, Marker botMarker)
    {
        var result = await _bot.ChooseMoveAsync(new BotTurnContext(board, botMarker, board.EmptyPositions(), []));
        Assert.True(result.Succeeded, $"The bot gave no move: {result.FailureReason}");
        return result.Position!.Value;
    }

    [Fact]
    public async Task MX1_it_is_the_Hard_strategy_and_always_available()
    {
        Assert.Equal(Difficulty.Hard, _bot.Difficulty);
        Assert.True(await _bot.IsAvailableAsync());
    }

    [Theory]
    [InlineData("X..", "...", "...")]
    [InlineData("X.O", ".X.", "...")]
    [InlineData("XOX", "OX.", "...")]
    [InlineData("XOX", ".OX", "OX.")]
    public async Task MX2_it_chooses_an_empty_cell_on_the_board(string r0, string r1, string r2)
    {
        var board = BoardOf(r0, r1, r2);

        var move = await ChooseAsync(board, Marker.O);

        Assert.True(board.Contains(move));
        Assert.False(board.IsOccupied(move));
    }

    [Fact]
    public async Task MX3_it_takes_a_winning_move()
    {
        // O can win at (1,2); X also threatens (0,1). Winning beats blocking.
        var board = BoardOf(
            "X.X",
            "OO.",
            "X..");

        var move = await ChooseAsync(board, Marker.O);

        Assert.Equal(new Position(1, 2), move);
    }

    [Fact]
    public async Task MX4_it_blocks_the_opponents_winning_move()
    {
        // X threatens the top row at (0,2); O has no win of its own.
        var board = BoardOf(
            "XX.",
            ".O.",
            "...");

        var move = await ChooseAsync(board, Marker.O);

        Assert.Equal(new Position(0, 2), move);
    }

    [Fact]
    public async Task MX5_it_never_loses_against_any_sequence_of_moves()
    {
        var gamesPlayed = 0;

        async Task PlayAllFrom(Board board)
        {
            foreach (var xMove in board.EmptyPositions())
            {
                var afterX = board.With(xMove, Marker.X);
                if (afterX.HasWinningLine(Marker.X))
                    Assert.Fail($"X won. Board before X's move had {9 - board.EmptyPositions().Count} markers.");
                if (afterX.IsFull()) { gamesPlayed++; continue; }

                var oMove = await ChooseAsync(afterX, Marker.O);
                var afterO = afterX.With(oMove, Marker.O);
                if (afterO.HasWinningLine(Marker.O) || afterO.IsFull()) { gamesPlayed++; continue; }

                await PlayAllFrom(afterO);
            }
        }

        await PlayAllFrom(Board.Empty);

        Assert.True(gamesPlayed > 100, $"Only {gamesPlayed} games were played; the search did not cover the game tree.");
    }

    [Fact]
    public async Task MX6_it_plays_for_the_marker_it_is_given()
    {
        // X to move: X wins at (0,2), while O threatens (1,2). An X bot must take its own win.
        var board = BoardOf(
            "XX.",
            "OO.",
            "...");

        var move = await ChooseAsync(board, Marker.X);

        Assert.Equal(new Position(0, 2), move);
    }
}
