using Microsoft.AspNetCore.SignalR;
using Tictactoe.Application.Common.Interfaces;
using Tictactoe.Application.Games;

namespace Tictactoe.Api.Realtime;

/// <summary>Sends GameUpdated { game, usedFallback } to everyone watching that game (GH-4).</summary>
internal sealed class SignalRGameNotifier(IHubContext<GameHub> hub) : IGameNotifier
{
    public const string GameUpdated = "GameUpdated";

    public sealed record GameUpdatedMessage(GameDto Game, bool UsedFallback);

    public Task GameUpdatedAsync(GameDto game, bool usedFallback, CancellationToken cancellationToken = default) =>
        hub.Clients.Group(GameHub.GroupFor(game.Id))
            .SendAsync(GameUpdated, new GameUpdatedMessage(game, usedFallback), cancellationToken);
}
