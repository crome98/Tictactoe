using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Tictactoe.Application.Bots;
using Tictactoe.Application.Common.Interfaces;
using Tictactoe.Application.Games;

namespace Tictactoe.Application;

/// <summary>
/// Registers everything Application owns. Acceptance criteria: docs/acceptance-criteria/ApplicationServices.md.
/// This is the only production code allowed to create use cases (AS-6).
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services, BotOptions botOptions)
    {
        ArgumentNullException.ThrowIfNull(botOptions);
        ArgumentOutOfRangeException.ThrowIfLessThan(botOptions.MaxAttempts, 1, $"{nameof(BotOptions)}.{nameof(BotOptions.MaxAttempts)}");
        ArgumentOutOfRangeException.ThrowIfNegative(botOptions.RetryBaseDelayMs, $"{nameof(BotOptions)}.{nameof(BotOptions.RetryBaseDelayMs)}");
        if (botOptions.RetryJitter is < 0 or > 1 || double.IsNaN(botOptions.RetryJitter))
            throw new ArgumentOutOfRangeException($"{nameof(BotOptions)}.{nameof(BotOptions.RetryJitter)}",
                botOptions.RetryJitter, "Must be between 0 and 1.");

        services.AddSingleton(botOptions);
        services.TryAddSingleton(TimeProvider.System);   // waits between bot attempts; tests replace it

        // Use cases: one per request scope.
        services.AddScoped<IUseCase<CreateGameRequest, GameDto>, CreateGame>();
        services.AddScoped<IUseCase<GetGameRequest, GameDto>, GetGame>();
        services.AddScoped<IUseCase<MakeMoveRequest, MakeMoveResponse>, MakeMove>();
        services.AddScoped<IUseCase<RestartGameRequest, GameDto>, RestartGame>();
        services.AddScoped<IUseCase<PlayBotTurnRequest>, PlayBotTurn>();
        services.AddScoped<IUseCase<ResumeBotTurnRequest>, ResumeBotTurn>();
        services.AddScoped<IUseCase<GetBotsRequest, IReadOnlyList<BotDto>>, GetBots>();

        // Bots: stateless, shared. Infrastructure adds the Normal (Gemini) strategy as another IBotStrategy.
        services.AddSingleton<IBotStrategy, MinimaxBotStrategy>();
        services.AddSingleton<IBotStrategyResolver, BotStrategyResolver>();

        return services;
    }
}
