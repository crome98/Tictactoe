using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Tictactoe.Application.Bots;
using Tictactoe.Application.Common.Interfaces;
using Tictactoe.Domain.Games;

namespace Tictactoe.Infrastructure.Bots;

/// <summary>
/// Runs each bot turn in the background, in its own DI scope, and logs anything that goes wrong (PB-9).
/// Registered as a singleton; it never holds scoped services itself.
/// Acceptance criteria: docs/acceptance-criteria/BackgroundBotTurnScheduler.md.
/// </summary>
internal sealed class BackgroundBotTurnScheduler(
    IServiceScopeFactory scopes,
    ILogger<BackgroundBotTurnScheduler> logger) : IBotTurnScheduler
{
    public void Schedule(GameId id) => _ = Task.Run(() => RunTurnAsync(id));

    private async Task RunTurnAsync(GameId id)
    {
        try
        {
            // A new scope per turn: the request that scheduled the turn may already be gone.
            await using var scope = scopes.CreateAsyncScope();
            var playBotTurn = scope.ServiceProvider.GetRequiredService<IUseCase<PlayBotTurnRequest>>();
            await playBotTurn.ExecuteAsync(new PlayBotTurnRequest(id));
        }
        catch (Exception ex)
        {
            // The game stays on the bot's turn, so ResumeBotTurn can start it again.
            logger.LogError(ex, "Bot turn for game {GameId} failed", id.Value);
        }
    }
}
