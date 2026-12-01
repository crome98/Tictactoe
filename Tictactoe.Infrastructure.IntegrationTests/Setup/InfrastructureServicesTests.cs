using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Tictactoe.Application;
using Tictactoe.Application.Bots;
using Tictactoe.Application.Common.Exceptions;
using Tictactoe.Application.Common.Interfaces;
using Tictactoe.Application.Games;
using Tictactoe.Domain.Games;
using Tictactoe.Infrastructure.IntegrationTests.Mocks;

namespace Tictactoe.Infrastructure.IntegrationTests.Setup;

/// <summary>docs/acceptance-criteria/InfrastructureServices.md</summary>
public sealed class InfrastructureServicesTests : IDisposable
{
    private const string Key = "test-key-0123456789";

    private readonly MockGameNotifier _notifier = new();
    private readonly MockHttpMessageHandler _http = new();
    private readonly List<ServiceProvider> _built = new();

    private static Dictionary<string, string?> WithKey(params (string Name, string Value)[] more)
    {
        var settings = new Dictionary<string, string?> { ["Gemini:ApiKey"] = Key };
        foreach (var (name, value) in more) settings[name] = value;
        return settings;
    }

    /// <summary>Application + Infrastructure + a mock notifier; Gemini HTTP goes to the mock handler.</summary>
    private ServiceProvider Build(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        services.AddApplicationServices(new BotOptions());
        services.AddInfrastructureServices(configuration);
        services.AddSingleton<IGameNotifier>(_notifier);
        services.ConfigureHttpClientDefaults(client => client.ConfigurePrimaryHttpMessageHandler(() => _http));

        var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
        _built.Add(provider);
        return provider;
    }

    public void Dispose() => _built.ForEach(p => p.Dispose());

    private static async Task<TResponse> InARequestAsync<TRequest, TResponse>(ServiceProvider provider, TRequest request)
    {
        using var scope = provider.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IUseCase<TRequest, TResponse>>().ExecuteAsync(request);
    }

    private static Task<GameDto> CreateAsync(ServiceProvider provider, GameMode mode, Difficulty? difficulty) =>
        InARequestAsync<CreateGameRequest, GameDto>(provider, new CreateGameRequest(mode, difficulty));

    // ---- Registration ----

    [Fact]
    public void IS1_the_container_passes_scope_and_build_validation_with_and_without_a_key()
    {
        Assert.Null(Record.Exception(() => Build(WithKey())));
        Assert.Null(Record.Exception(() => Build(new Dictionary<string, string?>())));
    }

    [Fact]
    public async Task IS2_a_game_created_in_one_request_can_be_loaded_in_another()
    {
        var provider = Build(WithKey());

        var created = await CreateAsync(provider, GameMode.VsFriend, null);
        var loaded = await InARequestAsync<GetGameRequest, GameDto>(provider, new GetGameRequest(new GameId(created.Id)));

        Assert.Equal(created.Id, loaded.Id);
    }

    [Fact]
    public async Task IS3_a_game_created_through_the_real_adapters_has_generated_names()
    {
        var provider = Build(WithKey());

        var game = await CreateAsync(provider, GameMode.VsBot, Difficulty.Hard);

        Assert.Matches("^[A-Z][a-z]+ [A-Z][a-z]+$", game.PlayerX.DisplayName);
        Assert.Matches("^[A-Z][a-z]+ [A-Z][a-z]+$", game.PlayerO.DisplayName);
    }

    [Fact]
    public async Task IS4_a_bot_turn_scheduled_by_a_request_runs_after_the_request_has_ended()
    {
        var provider = Build(WithKey());
        var game = await CreateAsync(provider, GameMode.VsBot, Difficulty.Hard);

        var move = await InARequestAsync<MakeMoveRequest, MakeMoveResponse>(provider, new MakeMoveRequest(new GameId(game.Id), 1, 1));

        Assert.True(move.Game.IsBotTurn);
        await Eventually.TrueAsync(() => !_notifier.Pushes.IsEmpty, "the bot's move to be pushed");
        var pushed = Assert.Single(_notifier.Pushes);
        Assert.False(pushed.Game.IsBotTurn);
        Assert.False(pushed.UsedFallback);                                // Minimax played it
    }

    [Fact]
    public async Task IS5_with_a_key_normal_is_gemini_and_hard_is_still_minimax()
    {
        var bots = Build(WithKey()).GetRequiredService<IBotStrategyResolver>();

        var normal = bots.Resolve(Difficulty.Normal);
        var hard = bots.Resolve(Difficulty.Hard);

        Assert.Equal(Difficulty.Normal, normal.Difficulty);
        Assert.True(await normal.IsAvailableAsync());
        Assert.Equal(Difficulty.Hard, hard.Difficulty);
        Assert.NotSame(normal, hard);
    }

    // ---- Gemini settings ----

    [Fact]
    public async Task IS6_the_configured_key_base_url_and_model_are_used()
    {
        var provider = Build(WithKey(("Gemini:BaseUrl", "https://gemini.example.test/v1/"), ("Gemini:Model", "gemini-configured")));
        _http.RepliesWith(HttpStatusCode.OK, """{"status": "completed", "steps": [{"type": "model_output", "content": [{"type": "text", "text": "{\"row\": 1, \"col\": 1}"}]}]}""");
        var normal = provider.GetRequiredService<IBotStrategyResolver>().Resolve(Difficulty.Normal);

        var result = await normal.ChooseMoveAsync(new BotTurnContext(Board.Empty, Marker.O, Board.Empty.EmptyPositions(), []));

        Assert.Equal(new Position(1, 1), result.Position);
        var sent = Assert.Single(_http.Requests);
        Assert.Equal("https://gemini.example.test/v1/interactions", sent.Uri.ToString());
        Assert.Equal(Key, sent.Headers["x-goog-api-key"]);
        Assert.Equal("gemini-configured", JsonDocument.Parse(sent.Body).RootElement.GetProperty("model").GetString());
    }

    [Fact]
    public async Task IS6_the_configured_timeout_is_used()
    {
        var provider = Build(WithKey(("Gemini:TimeoutSeconds", "0.2")));
        _http.Hangs();
        var normal = provider.GetRequiredService<IBotStrategyResolver>().Resolve(Difficulty.Normal);

        var result = await normal.ChooseMoveAsync(new BotTurnContext(Board.Empty, Marker.O, Board.Empty.EmptyPositions(), []));

        Assert.Contains("timeout", result.FailureReason);
    }

    [Fact]
    public async Task IS7_without_a_gemini_section_the_app_starts_normal_is_unavailable_and_hard_works()
    {
        var provider = Build(new Dictionary<string, string?>());

        Assert.False(await provider.GetRequiredService<IBotStrategyResolver>().Resolve(Difficulty.Normal).IsAvailableAsync());
        await Assert.ThrowsAsync<BotUnavailableException>(() => CreateAsync(provider, GameMode.VsBot, Difficulty.Normal));
        Assert.Equal(Difficulty.Hard, (await CreateAsync(provider, GameMode.VsBot, Difficulty.Hard)).Difficulty);
    }

    [Theory]
    [InlineData("Gemini:BaseUrl", "not a url")]
    [InlineData("Gemini:BaseUrl", "/v1/")]
    [InlineData("Gemini:BaseUrl", "ftp://gemini.example.test/v1/")]
    [InlineData("Gemini:Model", "")]
    [InlineData("Gemini:Model", "   ")]
    [InlineData("Gemini:TimeoutSeconds", "0")]
    [InlineData("Gemini:TimeoutSeconds", "-1")]
    public void IS8_settings_that_cannot_work_are_a_setup_error_at_startup(string setting, string value)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(WithKey((setting, value))).Build();

        var error = Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddInfrastructureServices(configuration));

        Assert.Contains(setting, error.Message);
        Assert.DoesNotContain(Key, error.Message);
    }
}
