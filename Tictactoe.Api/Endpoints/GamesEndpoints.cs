using Tictactoe.Application.Bots;
using Tictactoe.Application.Common.Exceptions;
using Tictactoe.Application.Common.Interfaces;
using Tictactoe.Application.Games;
using Tictactoe.Domain.Games;

namespace Tictactoe.Api.Endpoints;

/// <summary>
/// The /api/games endpoint group. HTTP shape only: parse input, call the use case, pick the status code.
/// Game rules stay in the game (an off-board move reaches it and comes back as OutOfBounds, GA-12).
/// Contract: docs/acceptance-criteria/GamesApi.md.
/// </summary>
public static class GamesEndpoints
{
    public sealed record CreateGameBody(GameMode? Mode, Difficulty? Difficulty);

    public sealed record MakeMoveBody(int? Row, int? Col);

    public static IEndpointRouteBuilder MapGamesEndpoints(this IEndpointRouteBuilder app)
    {
        var games = app.MapGroup("/api/games").WithTags("Games");

        games.MapPost("/", async (CreateGameBody body, IUseCase<CreateGameRequest, GameDto> createGame, CancellationToken ct) =>
            {
                var mode = body.Mode ?? throw new InvalidRequestException("'mode' is required.");
                var game = await createGame.ExecuteAsync(new CreateGameRequest(mode, body.Difficulty), ct);
                return TypedResults.Created($"/api/games/{game.Id}", game);
            })
            .WithName("CreateGame");

        games.MapGet("/{id:guid}", async (Guid id, IUseCase<GetGameRequest, GameDto> getGame, CancellationToken ct) =>
                TypedResults.Ok(await getGame.ExecuteAsync(new GetGameRequest(new GameId(id)), ct)))
            .WithName("GetGame");

        games.MapPost("/{id:guid}/moves", async (Guid id, MakeMoveBody body, IUseCase<MakeMoveRequest, MakeMoveResponse> makeMove, CancellationToken ct) =>
            {
                if (body.Row is not { } row || body.Col is not { } col)
                    throw new InvalidRequestException("'row' and 'col' are required.");
                return TypedResults.Ok(await makeMove.ExecuteAsync(new MakeMoveRequest(new GameId(id), row, col), ct));
            })
            .WithName("MakeMove");

        games.MapPost("/{id:guid}/restart", async (Guid id, IUseCase<RestartGameRequest, GameDto> restartGame, CancellationToken ct) =>
                TypedResults.Ok(await restartGame.ExecuteAsync(new RestartGameRequest(new GameId(id)), ct)))
            .WithName("RestartGame");

        games.MapPost("/{id:guid}/bot-turn", async (Guid id, IUseCase<ResumeBotTurnRequest> resumeBotTurn, CancellationToken ct) =>
            {
                await resumeBotTurn.ExecuteAsync(new ResumeBotTurnRequest(new GameId(id)), ct);
                return TypedResults.Accepted((string?)null);
            })
            .WithName("ResumeBotTurn");

        return app;
    }
}
