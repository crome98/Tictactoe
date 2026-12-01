using Tictactoe.Application.Common.Exceptions;
using Tictactoe.Application.Common.Interfaces;
using Tictactoe.Domain.Games;

namespace Tictactoe.Application.Games;

public sealed record RestartGameRequest(GameId GameId);

/// <summary>Clears the board for a new round. Acceptance criteria: docs/acceptance-criteria/RestartGame.md.</summary>
internal sealed class RestartGame(IGameRepository repository) : IUseCase<RestartGameRequest, GameDto>
{
    public async Task<GameDto> ExecuteAsync(RestartGameRequest request, CancellationToken cancellationToken = default)
    {
        var id = request.GameId;
        var game = await repository.GetAsync(id, cancellationToken)
            ?? throw new GameNotFoundException(id);

        game.Restart();
        await repository.UpdateAsync(game, cancellationToken);   // throws GameConcurrencyException on conflict

        var saved = await repository.GetAsync(id, cancellationToken) ?? throw new GameNotFoundException(id);
        return GameDto.From(saved);
    }
}
