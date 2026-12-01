using Tictactoe.Application.Common.Interfaces;
using Tictactoe.Domain.Games;

namespace Tictactoe.Application.UnitTests.Mocks;

/// <summary>A strategy whose availability and moves are set by the test.</summary>
public sealed class MockBotStrategy(Difficulty difficulty, bool available = true) : IBotStrategy
{
    private readonly Queue<BotMoveResult> _answers = new();

    public Difficulty Difficulty { get; } = difficulty;
    public bool Available { get; set; } = available;
    public List<BotTurnContext> ContextsSeen { get; } = new();

    /// <summary>Queues the answers the strategy gives, one per call.</summary>
    public MockBotStrategy Answers(params BotMoveResult[] answers)
    {
        foreach (var a in answers) _answers.Enqueue(a);
        return this;
    }

    public Task<bool> IsAvailableAsync(CancellationToken cancellationToken = default) => Task.FromResult(Available);

    public Task<BotMoveResult> ChooseMoveAsync(BotTurnContext context, CancellationToken cancellationToken = default)
    {
        ContextsSeen.Add(context);
        return Task.FromResult(_answers.Count > 0 ? _answers.Dequeue() : BotMoveResult.Failed("no answer queued"));
    }
}

public sealed class MockBotStrategyResolver : IBotStrategyResolver
{
    public MockBotStrategy Normal { get; } = new(Difficulty.Normal);
    public MockBotStrategy Hard { get; } = new(Difficulty.Hard);

    public IBotStrategy Resolve(Difficulty difficulty) => difficulty == Difficulty.Normal ? Normal : Hard;
}
