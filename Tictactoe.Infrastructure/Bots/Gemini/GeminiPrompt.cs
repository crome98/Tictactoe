using System.Text;
using Tictactoe.Application.Common.Interfaces;
using Tictactoe.Domain.Games;

namespace Tictactoe.Infrastructure.Bots.Gemini;

/// <summary>Writes one turn's situation as plain text for Gemini. Uses only the given context (stateless, GM-7).</summary>
internal static class GeminiPrompt
{
    public static string Build(BotTurnContext context)
    {
        var text = new StringBuilder();

        // 1. The rules (GM-15, GM-18): fixed information first, in generic words, with no advice and no hints about this board.
        text.AppendLine(
            $"Tic-tac-toe is played on a {Board.Size}x{Board.Size} board. " +
            "The two players take turns placing their own marker on an empty cell. X moves first. " +
            "A player wins when their marker fills a whole row, a whole column or a whole diagonal. " +
            "If the board is full and nobody has won, the game is a draw. " +
            "The game ends at once when someone wins or the board is full.");

        // 2. The goal (GM-17).
        text.AppendLine();
        text.AppendLine("Your goal: win. If you cannot win, avoid losing. Otherwise aim for a draw.");

        // 3. The current game: this turn's facts (GM-16, GM-6).
        text.AppendLine();
        text.AppendLine($"Now the current game. You play {context.BotMarker}. Your opponent plays {context.BotMarker.Opponent()}.");
        text.AppendLine("Rows and columns count from 0. The board, top row first (. = empty):");
        for (var row = 0; row < Board.Size; row++)
        {
            var cells = Enumerable.Range(0, Board.Size).Select(col => Symbol(context.Board.CellAt(new Position(row, col))));
            text.AppendLine(string.Join(' ', cells));
        }

        text.AppendLine("Legal moves (row,col): " + string.Join(' ', context.LegalMoves.Select(Format)));

        foreach (var rejected in context.PreviousRejections)
            text.AppendLine($"{Format(rejected.Position)} was rejected: {Describe(rejected.Reason)}. Do not choose it again.");

        // 4. The request (GM-19).
        text.AppendLine();
        text.Append("Answer with the row and col of one legal move.");
        return text.ToString();
    }

    private static string Format(Position p) => $"({p.Row},{p.Col})";

    private static string Symbol(Marker marker) => marker switch
    {
        Marker.X => "X",
        Marker.O => "O",
        _ => ".",
    };

    private static string Describe(MoveRejection reason) => reason switch
    {
        MoveRejection.CellOccupied => "cell occupied",
        MoveRejection.OutOfBounds => "out of bounds",
        MoveRejection.NotYourTurn => "not your turn",
        MoveRejection.GameOver => "game over",
        _ => reason.ToString(),
    };
}
