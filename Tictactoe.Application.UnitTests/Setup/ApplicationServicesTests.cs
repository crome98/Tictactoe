using Microsoft.Extensions.DependencyInjection;
using Tictactoe.Application.Bots;
using Tictactoe.Application.Common.Interfaces;
using Tictactoe.Application.Games;
using Tictactoe.Application.UnitTests.Mocks;
using Tictactoe.Domain.Games;

namespace Tictactoe.Application.UnitTests.Setup;

/// <summary>docs/acceptance-criteria/ApplicationServices.md (AS-1 … AS-5)</summary>
public class ApplicationServicesTests
{
    private readonly MockGameRepository _repository = new();
    private readonly MockGameNotifier _notifier = new();
    private readonly MockBotStrategy _normal = new(Difficulty.Normal);

    /// <summary>AddApplicationServices plus mocks for what Infrastructure will provide.</summary>
    /// <param name="time">Replaces the real clock, so bot turns do not really wait between attempts.</param>
    private ServiceProvider Build(BotOptions? options = null, TimeProvider? time = null)
    {
        var services = new ServiceCollection();
        services.AddApplicationServices(options ?? new BotOptions());
        if (time is not null)
            services.AddSingleton(time);

        services.AddSingleton<IGameRepository>(_repository);
        services.AddSingleton<INameGenerator, FixedNameGenerator>();
        services.AddSingleton<IBotTurnScheduler, MockBotTurnScheduler>();
        services.AddSingleton<IGameNotifier>(_notifier);
        services.AddSingleton<IBotStrategy>(_normal);   // Normal (Gemini) comes from Infrastructure

        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }

    public static TheoryData<Type> UseCases =>
    [
        typeof(IUseCase<CreateGameRequest, GameDto>),
        typeof(IUseCase<GetGameRequest, GameDto>),
        typeof(IUseCase<MakeMoveRequest, MakeMoveResponse>),
        typeof(IUseCase<RestartGameRequest, GameDto>),
        typeof(IUseCase<PlayBotTurnRequest>),
        typeof(IUseCase<ResumeBotTurnRequest>),
        typeof(IUseCase<GetBotsRequest, IReadOnlyList<BotDto>>),
    ];

    [Theory]
    [MemberData(nameof(UseCases))]
    public void AS1_each_use_case_can_be_obtained_from_a_request_scope(Type useCase)
    {
        using var provider = Build();
        using var scope = provider.CreateScope();

        Assert.NotNull(scope.ServiceProvider.GetService(useCase));
    }

    [Fact]
    public void AS2_the_container_passes_scope_and_build_validation()
    {
        var error = Record.Exception(() => Build().Dispose());

        Assert.Null(error);
    }

    [Fact]
    public async Task AS3_hard_is_minimax_out_of_the_box_and_normal_comes_from_infrastructure()
    {
        using var provider = Build();
        var bots = provider.GetRequiredService<IBotStrategyResolver>();
        var board = Board.Empty                                  // O to move, O wins at (0,2)
            .With(new Position(0, 0), Marker.O).With(new Position(0, 1), Marker.O)
            .With(new Position(1, 0), Marker.X).With(new Position(1, 1), Marker.X).With(new Position(2, 2), Marker.X);

        var hard = bots.Resolve(Difficulty.Hard);
        var move = await hard.ChooseMoveAsync(new BotTurnContext(board, Marker.O, board.EmptyPositions(), []));

        Assert.True(await hard.IsAvailableAsync());
        Assert.Equal(new Position(0, 2), move.Position);
        Assert.Same(_normal, bots.Resolve(Difficulty.Normal));
    }

    [Fact]
    public async Task AS4_without_settings_the_bot_gets_three_attempts()
    {
        var used = await PlayNormalBotTurnAsync(options: null,
            BotMoveResult.Failed("1"), BotMoveResult.Failed("2"), BotMoveResult.Failed("3"),
            BotMoveResult.Success(new Position(2, 2)));

        Assert.True(used.Fallback);                              // the 4th answer was never reached
    }

    [Fact]
    public async Task AS4_the_bot_options_passed_in_decide_the_number_of_attempts()
    {
        var used = await PlayNormalBotTurnAsync(new BotOptions { MaxAttempts = 4 },
            BotMoveResult.Failed("1"), BotMoveResult.Failed("2"), BotMoveResult.Failed("3"),
            BotMoveResult.Success(new Position(2, 2)));

        Assert.False(used.Fallback);
        Assert.Equal(Marker.O, used.Game.Board.CellAt(new Position(2, 2)));
    }

    public static TheoryData<BotOptions, string> InvalidSettings => new()
    {
        { new BotOptions { MaxAttempts = 0 }, nameof(BotOptions.MaxAttempts) },
        { new BotOptions { MaxAttempts = -1 }, nameof(BotOptions.MaxAttempts) },
        { new BotOptions { RetryBaseDelayMs = -1 }, nameof(BotOptions.RetryBaseDelayMs) },
        { new BotOptions { RetryJitter = -0.1 }, nameof(BotOptions.RetryJitter) },
        { new BotOptions { RetryJitter = 1.1 }, nameof(BotOptions.RetryJitter) },
    };

    [Theory]
    [MemberData(nameof(InvalidSettings))]
    public void AS5_invalid_bot_settings_are_a_setup_error(BotOptions options, string setting)
    {
        var services = new ServiceCollection();

        var error = Assert.Throws<ArgumentOutOfRangeException>(() => services.AddApplicationServices(options));

        Assert.Contains(setting, error.Message);
    }

    [Fact]
    public void AS5_the_default_bot_settings_are_valid()
    {
        var error = Record.Exception(() => new ServiceCollection().AddApplicationServices(new BotOptions()));

        Assert.Null(error);
    }

    /// <summary>Runs one Normal bot turn through the container; returns whether the fallback was used.</summary>
    private async Task<(bool Fallback, Game Game)> PlayNormalBotTurnAsync(BotOptions? options, params BotMoveResult[] answers)
    {
        var seeded = await _repository.SeedAsync(GameSeeds.NewBotGame(Difficulty.Normal), (0, 0));
        _normal.Answers(answers);
        using var provider = Build(options, new MockTimeProvider());
        using var scope = provider.CreateScope();

        await scope.ServiceProvider.GetRequiredService<IUseCase<PlayBotTurnRequest>>()
            .ExecuteAsync(new PlayBotTurnRequest(seeded.Id));

        return (Assert.Single(_notifier.Pushes).UsedFallback, (await _repository.GetAsync(seeded.Id))!);
    }
}
