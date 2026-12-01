using Tictactoe.Application.Common.Exceptions;
using Tictactoe.Application.Common.Interfaces;
using Tictactoe.Domain.Games;

namespace Tictactoe.Application.Games;

public sealed record CreateGameRequest(GameMode Mode, Difficulty? Difficulty);

/// <summary>Starts a new game. Acceptance criteria: docs/acceptance-criteria/CreateGame.md.</summary>
internal sealed class CreateGame(
    IGameRepository repository,
    INameGenerator names,
    IBotStrategyResolver bots) : IUseCase<CreateGameRequest, GameDto>
{
    public async Task<GameDto> ExecuteAsync(CreateGameRequest request, CancellationToken cancellationToken = default)
    {
        var (mode, difficulty) = (request.Mode, request.Difficulty);
        var settings = await SettingsForAsync(mode, difficulty, cancellationToken);

        var playerX = Player.Create(names.Generate(PlayerKind.Human), Marker.X, PlayerKind.Human);
        var oKind = mode == GameMode.VsBot ? PlayerKind.Bot : PlayerKind.Human;
        var playerO = Player.Create(names.Generate(oKind), Marker.O, oKind);

        var game = Game.Create(settings, playerX, playerO);
        await repository.CreateAsync(game, cancellationToken);

        return GameDto.From(game);
    }

    private async Task<GameSettings> SettingsForAsync(GameMode mode, Difficulty? difficulty, CancellationToken cancellationToken)
    {
        if (mode == GameMode.VsFriend)
            return GameSettings.VsFriend();

        if (difficulty is not { } level)
            throw new InvalidRequestException("A VsBot game needs a difficulty.");

        if (!await bots.Resolve(level).IsAvailableAsync(cancellationToken))
            throw new BotUnavailableException(level);

        return GameSettings.VsBot(level);
    }
}
