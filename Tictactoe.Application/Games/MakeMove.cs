using Tictactoe.Application.Common.Exceptions;
using Tictactoe.Application.Common.Interfaces;
using Tictactoe.Domain.Games;

namespace Tictactoe.Application.Games;

public sealed record MakeMoveRequest(GameId GameId, int Row, int Col);

/// <summary>The outcome of a human move: accepted, or rejected with a reason, plus the game's state.</summary>
public sealed record MakeMoveResponse(bool Accepted, MoveRejection? Rejection, GameDto Game);

/// <summary>
/// Plays a move for the human whose turn it is (single device).
/// Acceptance criteria: docs/acceptance-criteria/MakeMove.md.
/// </summary>
internal sealed class MakeMove(IGameRepository repository, IBotTurnScheduler botTurns)
    : IUseCase<MakeMoveRequest, MakeMoveResponse>
{
    public async Task<MakeMoveResponse> ExecuteAsync(MakeMoveRequest request, CancellationToken cancellationToken = default)
    {
        var (id, row, col) = (request.GameId, request.Row, request.Col);
        var game = await repository.GetAsync(id, cancellationToken)
            ?? throw new GameNotFoundException(id);

        // Single device: the move belongs to whoever's turn it is, if that is a human.
        // During the bot's turn the move is attributed to the human (player X), and the rules reject it.
        var mover = game.CurrentPlayer().Kind == PlayerKind.Human ? game.CurrentPlayer() : game.PlayerX;

        var result = game.MakeMove(mover.Id, new Position(row, col));
        if (!result.Accepted)
            return new MakeMoveResponse(false, result.Rejection, GameDto.From(game));

        await repository.UpdateAsync(game, cancellationToken);   // throws GameConcurrencyException on conflict

        var saved = await repository.GetAsync(id, cancellationToken) ?? throw new GameNotFoundException(id);
        var dto = GameDto.From(saved);

        if (dto.IsBotTurn)
            botTurns.Schedule(id);

        return new MakeMoveResponse(true, null, dto);
    }
}
