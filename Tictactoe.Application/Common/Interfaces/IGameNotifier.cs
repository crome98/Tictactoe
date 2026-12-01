using Tictactoe.Application.Games;

namespace Tictactoe.Application.Common.Interfaces;

/// <summary>Pushes a game's new state to everyone viewing it (SignalR in the web app).</summary>
public interface IGameNotifier
{
    Task GameUpdatedAsync(GameDto game, bool usedFallback, CancellationToken cancellationToken = default);
}
