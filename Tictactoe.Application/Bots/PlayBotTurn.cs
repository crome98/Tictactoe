using Tictactoe.Application.Common.Exceptions;
using Tictactoe.Application.Common.Interfaces;
using Tictactoe.Application.Games;
using Tictactoe.Domain.Games;

namespace Tictactoe.Application.Bots;

public sealed record PlayBotTurnRequest(GameId GameId);

/// <summary>
/// Plays the bot's move, with retries (exponential backoff with jitter after failures) and a random fallback,
/// then pushes the new state.
/// Runs in the background. Acceptance criteria: docs/acceptance-criteria/PlayBotTurn.md.
/// Unexpected errors pass up to the caller (the background scheduler logs them).
/// </summary>
internal sealed class PlayBotTurn(
    IGameRepository repository,
    IBotStrategyResolver bots,
    IGameNotifier notifier,
    BotOptions options,
    TimeProvider time) : IUseCase<PlayBotTurnRequest>
{
    public async Task ExecuteAsync(PlayBotTurnRequest request, CancellationToken cancellationToken = default)
    {
        var id = request.GameId;
        var game = await repository.GetAsync(id, cancellationToken);
        if (game is null || !IsBotsTurn(game))
            return;

        var bot = game.PlayerO;
        var usedFallback = !await TryStrategyAsync(game, bot, cancellationToken);
        if (usedFallback)
            PlayRandomLegalMove(game, bot);

        try
        {
            await repository.UpdateAsync(game, cancellationToken);
        }
        catch (GameConcurrencyException)
        {
            return;   // the game changed while the bot was thinking (e.g. a restart): discard the move
        }

        var saved = await repository.GetAsync(id, cancellationToken);
        if (saved is not null)
            await notifier.GameUpdatedAsync(GameDto.From(saved), usedFallback, cancellationToken);
    }

    private static bool IsBotsTurn(Game game) =>
        game.Settings.Mode == GameMode.VsBot
        && game.Status == GameStatus.InProgress
        && game.CurrentPlayer().Kind == PlayerKind.Bot;

    /// <summary>Asks the strategy up to MaxAttempts times. True if one of its moves was accepted.</summary>
    private async Task<bool> TryStrategyAsync(Game game, Player bot, CancellationToken cancellationToken)
    {
        var strategy = bots.Resolve(game.Settings.Difficulty!.Value);
        var rejections = new List<RejectedAttempt>();
        var failures = 0;

        for (var attempt = 1; attempt <= options.MaxAttempts; attempt++)
        {
            var context = new BotTurnContext(game.Board, bot.Marker, game.LegalMoves(), rejections.ToArray());
            var answer = await strategy.ChooseMoveAsync(context, cancellationToken);

            if (!answer.Succeeded)
            {
                if (!answer.CanRetry)
                    return false;                       // e.g. bad API key: asking again cannot help (PB-13)

                failures++;
                if (attempt < options.MaxAttempts)      // no wait after the last attempt (PB-12)
                    await Task.Delay(BackoffDelay(failures), time, cancellationToken);
                continue;
            }

            var position = answer.Position!.Value;
            var result = game.MakeMove(bot.Id, position);
            if (result.Accepted)
                return true;

            rejections.Add(new RejectedAttempt(position, result.Rejection!.Value));   // retried at once (PB-11)
        }

        return false;
    }

    /// <summary>base × 2^(failures−1), plus a random 0..jitter share of that (PB-10).</summary>
    private TimeSpan BackoffDelay(int failures)
    {
        var exponential = options.RetryBaseDelayMs * Math.Pow(2, failures - 1);
        var jitter = exponential * options.RetryJitter * Random.Shared.NextDouble();
        return TimeSpan.FromMilliseconds(exponential + jitter);
    }

    private static void PlayRandomLegalMove(Game game, Player bot)
    {
        var legal = game.LegalMoves();
        game.MakeMove(bot.Id, legal[Random.Shared.Next(legal.Count)]);
    }
}
