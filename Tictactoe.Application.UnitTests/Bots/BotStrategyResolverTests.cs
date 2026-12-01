using Tictactoe.Application.Bots;
using Tictactoe.Application.Common.Interfaces;
using Tictactoe.Application.UnitTests.Mocks;
using Tictactoe.Domain.Games;

namespace Tictactoe.Application.UnitTests.Bots;

/// <summary>docs/acceptance-criteria/BotStrategyResolver.md</summary>
public class BotStrategyResolverTests
{
    private readonly MockBotStrategy _normal = new(Difficulty.Normal);
    private readonly MockBotStrategy _hard = new(Difficulty.Hard);

    private static IBotStrategyResolver Resolver(params IBotStrategy[] strategies) => new BotStrategyResolver(strategies);

    [Theory]
    [InlineData(Difficulty.Normal)]
    [InlineData(Difficulty.Hard)]
    public void BR1_each_difficulty_gets_its_own_strategy(Difficulty difficulty)
    {
        var resolver = Resolver(_normal, _hard);

        var strategy = resolver.Resolve(difficulty);

        Assert.Same(difficulty == Difficulty.Normal ? _normal : _hard, strategy);
    }

    [Fact]
    public void BR2_a_difficulty_without_a_strategy_is_a_setup_error_naming_the_difficulty()
    {
        var resolver = Resolver(_hard);

        var error = Assert.Throws<InvalidOperationException>(() => resolver.Resolve(Difficulty.Normal));

        Assert.Contains(nameof(Difficulty.Normal), error.Message);
    }

    [Fact]
    public void BR3_two_strategies_for_one_difficulty_fail_when_the_resolver_is_created()
    {
        var error = Assert.Throws<InvalidOperationException>(
            () => Resolver(_hard, new MockBotStrategy(Difficulty.Hard)));

        Assert.Contains(nameof(Difficulty.Hard), error.Message);
    }

    [Fact]
    public void BR4_an_unavailable_strategy_is_still_returned()
    {
        _normal.Available = false;
        var resolver = Resolver(_normal, _hard);

        Assert.Same(_normal, resolver.Resolve(Difficulty.Normal));
    }
}
