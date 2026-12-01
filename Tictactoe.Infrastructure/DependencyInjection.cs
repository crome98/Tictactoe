using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Tictactoe.Application.Common.Interfaces;
using Tictactoe.Infrastructure.Bots;
using Tictactoe.Infrastructure.Bots.Gemini;
using Tictactoe.Infrastructure.Naming;
using Tictactoe.Infrastructure.Persistence;

namespace Tictactoe.Infrastructure;

/// <summary>
/// Registers every Infrastructure adapter behind its Application port.
/// Acceptance criteria: docs/acceptance-criteria/InfrastructureServices.md.
/// The .env file is loaded by Api; this only reads the configuration it is given.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructureServices(this IServiceCollection services, IConfiguration configuration)
    {
        var gemini = configuration.GetSection(GeminiOptions.SectionName).Get<GeminiOptions>() ?? new GeminiOptions();
        Validate(gemini);
        services.AddSingleton(gemini);

        // The store itself (IS-2); the others are stateless.
        services.AddSingleton<IGameRepository, InMemoryGameRepository>();
        services.AddSingleton<INameGenerator, RandomNameGenerator>();
        services.AddSingleton<IBotTurnScheduler, BackgroundBotTurnScheduler>();

        // Normal bot. Only GeminiOptions.TimeoutSeconds limits a call (IS-9), so the client's own 100 s limit is off.
        services.AddHttpClient(GeminiBotStrategy.HttpClientName, client => client.Timeout = Timeout.InfiniteTimeSpan);
        services.AddSingleton<IBotStrategy, GeminiBotStrategy>();

        return services;
    }

    /// <summary>Settings that cannot work fail at startup (IS-8). A missing key is fine: Normal is just unavailable (IS-7).</summary>
    private static void Validate(GeminiOptions options)
    {
        const string section = GeminiOptions.SectionName;

        if (!Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out var url) || url.Scheme is not ("https" or "http"))
            throw new InvalidOperationException($"{section}:{nameof(GeminiOptions.BaseUrl)} must be an absolute http(s) URL.");
        if (string.IsNullOrWhiteSpace(options.Model))
            throw new InvalidOperationException($"{section}:{nameof(GeminiOptions.Model)} must not be blank.");
        if (!(options.TimeoutSeconds > 0))
            throw new InvalidOperationException($"{section}:{nameof(GeminiOptions.TimeoutSeconds)} must be above 0.");
    }
}
