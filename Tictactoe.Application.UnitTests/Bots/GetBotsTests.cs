using Tictactoe.Application.Bots;
using Tictactoe.Application.Common.Interfaces;
using Tictactoe.Application.UnitTests.Mocks;
using Tictactoe.Domain.Games;

namespace Tictactoe.Application.UnitTests.Bots;

/// <summary>docs/acceptance-criteria/GetBots.md (BT-1 – BT-3)</summary>
public class GetBotsTests
{
    private readonly MockBotStrategyResolver _bots = new();
    private readonly MockGameRepository _repository = new();

    private IUseCase<GetBotsRequest, IReadOnlyList<BotDto>> GetBots() => new GetBots(_bots);

    [Fact]
    public async Task BT1_each_difficulty_is_listed_normal_then_hard_with_its_availability()
    {
        var bots = await GetBots().ExecuteAsync(new GetBotsRequest());

        Assert.Equal([new BotDto(Difficulty.Normal, true), new BotDto(Difficulty.Hard, true)], bots);
    }

    [Fact]
    public async Task BT2_without_a_gemini_key_normal_is_unavailable_and_hard_still_available()
    {
        _bots.Normal.Available = false;

        var bots = await GetBots().ExecuteAsync(new GetBotsRequest());

        Assert.Equal([new BotDto(Difficulty.Normal, false), new BotDto(Difficulty.Hard, true)], bots);
    }

    [Fact]
    public async Task BT3_it_needs_no_game_and_changes_nothing()
    {
        await GetBots().ExecuteAsync(new GetBotsRequest());

        Assert.Equal(0, _repository.Count);
        Assert.Empty(_bots.Normal.ContextsSeen);
        Assert.Empty(_bots.Hard.ContextsSeen);
    }
}
