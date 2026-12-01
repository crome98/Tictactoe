using Tictactoe.Application.Common.Exceptions;
using Tictactoe.Application.Common.Interfaces;
using Tictactoe.Application.Games;
using Tictactoe.Domain.Games;

namespace Tictactoe.Application.Bots;

public sealed record ResumeBotTurnRequest(GameId GameId);

/// <summary>
/// Starts the bot's turn again if it is still the bot's turn (recovers a lost turn).
/// Acceptance criteria: docs/acceptance-criteria/ResumeBotTurn.md.
/// </summary>
internal sealed class ResumeBotTurn(IGameRepository repository, IBotTurnScheduler botTurns)
    : IUseCase<ResumeBotTurnRequest>
{
    public async Task ExecuteAsync(ResumeBotTurnRequest request, CancellationToken cancellationToken = default)
    {
        var id = request.GameId;
        var game = await repository.GetAsync(id, cancellationToken)
            ?? throw new GameNotFoundException(id);

        if (GameDto.From(game).IsBotTurn)
            botTurns.Schedule(id);
    }
}
