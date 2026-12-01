using Tictactoe.Application.Common.Interfaces;
using Tictactoe.Application.Bots;
using Tictactoe.Application.Common.Exceptions;
using Tictactoe.Application.UnitTests.Mocks;
using Tictactoe.Domain.Games;

namespace Tictactoe.Application.UnitTests.Bots;

/// <summary>docs/acceptance-criteria/ResumeBotTurn.md</summary>
public class ResumeBotTurnTests
{
    private readonly MockGameRepository _repository = new();
    private readonly MockBotTurnScheduler _botTurns = new();

    private IUseCase<ResumeBotTurnRequest> ResumeBotTurn() => new ResumeBotTurn(_repository, _botTurns);

    [Fact]
    public async Task RB1_a_bot_turn_is_started_when_it_is_the_bots_turn()
    {
        var seeded = await _repository.SeedAsync(GameSeeds.NewBotGame(), (0, 0));

        await ResumeBotTurn().ExecuteAsync(new ResumeBotTurnRequest(seeded.Id));

        Assert.Equal([seeded.Id], _botTurns.Scheduled);
    }

    [Fact]
    public async Task RB2_nothing_is_started_when_the_human_is_to_move()
    {
        var seeded = await _repository.SeedAsync(GameSeeds.NewBotGame());

        await ResumeBotTurn().ExecuteAsync(new ResumeBotTurnRequest(seeded.Id));

        Assert.Empty(_botTurns.Scheduled);
    }

    [Fact]
    public async Task RB2_nothing_is_started_when_the_game_is_over()
    {
        var seeded = await _repository.SeedAsync(GameSeeds.NewBotGame(), (0, 0), (1, 0), (0, 1), (1, 1), (0, 2));

        await ResumeBotTurn().ExecuteAsync(new ResumeBotTurnRequest(seeded.Id));

        Assert.Empty(_botTurns.Scheduled);
    }

    [Fact]
    public async Task RB2_nothing_is_started_in_a_friend_game()
    {
        var seeded = await _repository.SeedAsync(GameSeeds.NewFriendGame(), (0, 0));

        await ResumeBotTurn().ExecuteAsync(new ResumeBotTurnRequest(seeded.Id));

        Assert.Empty(_botTurns.Scheduled);
    }

    [Fact]
    public async Task RB3_an_unknown_game_is_not_found()
    {
        var unknown = GameId.New();

        var error = await Assert.ThrowsAsync<GameNotFoundException>(() => ResumeBotTurn().ExecuteAsync(new ResumeBotTurnRequest(unknown)));

        Assert.Equal(unknown, error.GameId);
        Assert.Empty(_botTurns.Scheduled);
    }

    [Fact]
    public async Task RB4_calling_it_twice_is_safe_and_starts_a_turn_each_time()
    {
        var seeded = await _repository.SeedAsync(GameSeeds.NewBotGame(), (0, 0));

        await ResumeBotTurn().ExecuteAsync(new ResumeBotTurnRequest(seeded.Id));
        await ResumeBotTurn().ExecuteAsync(new ResumeBotTurnRequest(seeded.Id));

        Assert.Equal([seeded.Id, seeded.Id], _botTurns.Scheduled);
    }

    [Fact]
    public async Task RB5_it_never_changes_the_game()
    {
        var seeded = await _repository.SeedAsync(GameSeeds.NewBotGame(), (0, 0));

        await ResumeBotTurn().ExecuteAsync(new ResumeBotTurnRequest(seeded.Id));

        var stored = (await _repository.GetAsync(seeded.Id))!;
        Assert.Equal(seeded.Version, stored.Version);
        Assert.Equal(seeded.Board, stored.Board);
    }
}
