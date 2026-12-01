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
        text.AppendLine($"You play {context.BotMarker} in tic-tac-toe on a {Board.Size}x{Board.Size} board. Choose your next move.");
        text.AppendLine("Rows and columns count from 0. The board, top row first (. = empty):");
        for (var row = 0; row < Board.Size; row++)
        {
            var cells = Enumerable.Range(0, Board.Size).Select(col => Symbol(context.Board.CellAt(new Position(row, col))));
            text.AppendLine(string.Join(' ', cells));
        }

        text.AppendLine("Legal moves (row,col): " + string.Join(' ', context.LegalMoves.Select(Format)));

        foreach (var rejected in context.PreviousRejections)
            text.AppendLine($"{Format(rejected.Position)} was rejected: {Describe(rejected.Reason)}. Do not choose it again.");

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
