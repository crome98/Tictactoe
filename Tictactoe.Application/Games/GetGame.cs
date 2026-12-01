using Tictactoe.Application.Common.Exceptions;
using Tictactoe.Application.Common.Interfaces;
using Tictactoe.Domain.Games;

namespace Tictactoe.Application.Games;

public sealed record GetGameRequest(GameId GameId);

/// <summary>Reads a game's current state. Acceptance criteria: docs/acceptance-criteria/GetGame.md.</summary>
internal sealed class GetGame(IGameRepository repository) : IUseCase<GetGameRequest, GameDto>
{
    public async Task<GameDto> ExecuteAsync(GetGameRequest request, CancellationToken cancellationToken = default)
    {
        var id = request.GameId;
        var game = await repository.GetAsync(id, cancellationToken)
            ?? throw new GameNotFoundException(id);

        return GameDto.From(game);
    }
}
