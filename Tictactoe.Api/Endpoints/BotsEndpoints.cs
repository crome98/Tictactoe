using Tictactoe.Application.Bots;
using Tictactoe.Application.Common.Interfaces;

namespace Tictactoe.Api.Endpoints;

/// <summary>
/// GET /api/bots: which bot difficulties can be played right now. The start screen uses it.
/// Contract: docs/acceptance-criteria/GetBots.md.
/// </summary>
public static class BotsEndpoints
{
    public static IEndpointRouteBuilder MapBotsEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/bots", async (IUseCase<GetBotsRequest, IReadOnlyList<BotDto>> getBots, CancellationToken ct) =>
                TypedResults.Ok(await getBots.ExecuteAsync(new GetBotsRequest(), ct)))
            .WithTags("Bots")
            .WithName("GetBots");

        return app;
    }
}
