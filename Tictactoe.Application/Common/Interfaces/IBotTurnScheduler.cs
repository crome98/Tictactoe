using Tictactoe.Domain.Games;

namespace Tictactoe.Application.Common.Interfaces;

/// <summary>Starts a bot turn in the background and returns immediately.</summary>
public interface IBotTurnScheduler
{
    void Schedule(GameId id);
}
