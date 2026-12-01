using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Tictactoe.Application.Bots;
using Tictactoe.Application.Common.Interfaces;
using Tictactoe.Domain.Games;
using Tictactoe.Infrastructure.Bots;
using Tictactoe.Infrastructure.IntegrationTests.Mocks;

namespace Tictactoe.Infrastructure.IntegrationTests.Bots;

/// <summary>docs/acceptance-criteria/BackgroundBotTurnScheduler.md</summary>
public sealed class BackgroundBotTurnSchedulerTests : IDisposable
{
    private readonly BotTurnLog _turns = new();
    private readonly MockLogger<BackgroundBotTurnScheduler> _logger = new();
    private readonly ServiceProvider _provider;

    public BackgroundBotTurnSchedulerTests()
    {
        var services = new ServiceCollection();
        services.AddSingleton(_turns);
        services.AddScoped<IUseCase<PlayBotTurnRequest>, MockPlayBotTurn>();
        services.AddSingleton<ILogger<BackgroundBotTurnScheduler>>(_logger);
        services.AddSingleton<IBotTurnScheduler, BackgroundBotTurnScheduler>();
        _provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }

    public void Dispose() => _provider.Dispose();

    /// <summary>Schedules from inside a request scope, like MakeMove does, and ends that request.</summary>
    private void ScheduleFromARequest(GameId id)
    {
        using var request = _provider.CreateScope();
        request.ServiceProvider.GetRequiredService<IBotTurnScheduler>().Schedule(id);
    }

    private (GameId Id, TaskCompletionSource Release) SlowTurn()
    {
        var id = GameId.New();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _turns.Behaviours[id] = () => release.Task;
        return (id, release);
    }

    private GameId FailingTurn()
    {
        var id = GameId.New();
        _turns.Behaviours[id] = () => throw new InvalidOperationException("Gemini exploded");
        return id;
    }

    private MockPlayBotTurn TurnFor(GameId id) => _turns.Started.Single(t => t.Id == id).Turn;

    // ---- Running the turn ----

    [Fact]
    public async Task BS1_schedule_returns_before_the_turn_has_finished()
    {
        var (id, release) = SlowTurn();

        ScheduleFromARequest(id);

        Assert.DoesNotContain(id, _turns.Finished);
        release.SetResult();
        await Eventually.TrueAsync(() => _turns.Finished.Contains(id), "the turn to finish");
    }

    [Fact]
    public async Task BS2_the_bot_turn_runs_for_the_scheduled_game()
    {
        var id = GameId.New();

        ScheduleFromARequest(id);

        await Eventually.TrueAsync(() => _turns.Finished.Contains(id), "the turn to run");
        Assert.Single(_turns.Started, t => t.Id == id);
    }

    [Fact]
    public async Task BS3_each_turn_has_its_own_scope_which_is_disposed_when_it_ends()
    {
        var (first, releaseFirst) = SlowTurn();
        var (second, releaseSecond) = SlowTurn();

        ScheduleFromARequest(first);
        ScheduleFromARequest(second);
        await Eventually.TrueAsync(() => _turns.Started.Count == 2, "both turns to start");

        Assert.NotSame(TurnFor(first), TurnFor(second));
        Assert.False(TurnFor(first).Disposed);                       // still running
        releaseFirst.SetResult();
        releaseSecond.SetResult();
        await Eventually.TrueAsync(() => TurnFor(first).Disposed && TurnFor(second).Disposed, "both scopes to be disposed");
    }

    [Fact]
    public async Task BS3_a_failed_turns_scope_is_disposed_too()
    {
        var id = FailingTurn();

        ScheduleFromARequest(id);

        await Eventually.TrueAsync(() => _turns.Started.Any(t => t.Id == id) && TurnFor(id).Disposed, "the failed turn's scope to be disposed");
    }

    [Fact]
    public async Task BS4_the_turn_keeps_running_after_the_request_that_scheduled_it_has_ended()
    {
        var (id, release) = SlowTurn();

        ScheduleFromARequest(id);                                     // the request scope is disposed here
        await Eventually.TrueAsync(() => _turns.Started.Any(t => t.Id == id), "the turn to start");
        release.SetResult();

        await Eventually.TrueAsync(() => _turns.Finished.Contains(id), "the turn to finish");
        Assert.DoesNotContain(_logger.Entries, e => e.Level >= LogLevel.Error);
    }

    // ---- When the turn fails (PB-9) ----

    [Fact]
    public async Task BS5_an_exception_in_the_turn_is_logged_as_an_error_naming_the_game()
    {
        var id = FailingTurn();

        var error = Record.Exception(() => ScheduleFromARequest(id));

        Assert.Null(error);                                           // never reaches the caller
        await Eventually.TrueAsync(() => _logger.Entries.Any(e => e.Level == LogLevel.Error), "an error to be logged");
        var entry = _logger.Entries.Single(e => e.Level == LogLevel.Error);
        Assert.Contains(id.Value.ToString(), entry.Message);
        Assert.IsType<InvalidOperationException>(entry.Exception);
    }

    [Fact]
    public async Task BS6_after_a_failed_turn_later_turns_still_run()
    {
        var failing = FailingTurn();
        ScheduleFromARequest(failing);
        await Eventually.TrueAsync(() => _logger.Entries.Any(e => e.Level == LogLevel.Error), "the first turn to fail");

        var next = GameId.New();
        ScheduleFromARequest(next);

        await Eventually.TrueAsync(() => _turns.Finished.Contains(next), "the next turn to run");
    }
}
