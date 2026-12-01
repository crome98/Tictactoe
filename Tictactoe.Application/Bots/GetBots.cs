using Tictactoe.Application.Common.Interfaces;
using Tictactoe.Domain.Games;

namespace Tictactoe.Application.Bots;

public sealed record GetBotsRequest;

public sealed record BotDto(Difficulty Difficulty, bool Available);

/// <summary>
/// Lists each bot difficulty and whether it can be played right now (Normal needs a Gemini key).
/// Acceptance criteria: docs/acceptance-criteria/GetBots.md.
/// </summary>
internal sealed class GetBots(IBotStrategyResolver bots) : IUseCase<GetBotsRequest, IReadOnlyList<BotDto>>
{
    private static readonly Difficulty[] Order = [Difficulty.Normal, Difficulty.Hard];

    public async Task<IReadOnlyList<BotDto>> ExecuteAsync(GetBotsRequest request, CancellationToken cancellationToken = default)
    {
        var list = new List<BotDto>(Order.Length);
        foreach (var difficulty in Order)
            list.Add(new BotDto(difficulty, await bots.Resolve(difficulty).IsAvailableAsync(cancellationToken)));
        return list;
    }
}
