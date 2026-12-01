using Tictactoe.Application.Common.Interfaces;
using Tictactoe.Domain.Games;

namespace Tictactoe.Application.UnitTests.Mocks;

/// <summary>Records which games a bot turn was started for.</summary>
public sealed class MockBotTurnScheduler : IBotTurnScheduler
{
    public List<GameId> Scheduled { get; } = new();

    public void Schedule(GameId id) => Scheduled.Add(id);
}
