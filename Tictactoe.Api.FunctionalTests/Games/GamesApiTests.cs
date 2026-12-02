using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Tictactoe.Api.FunctionalTests.Mocks;
using Tictactoe.Application.Common.Exceptions;
using Tictactoe.Application.Common.Interfaces;
using Tictactoe.Domain.Games;

namespace Tictactoe.Api.FunctionalTests.Games;

/// <summary>docs/acceptance-criteria/GamesApi.md — the HTTP shape only; game rules are tested in Application.</summary>
public sealed class GamesApiTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private HttpClient Client() => _app.CreateClient();

    private static StringContent Json(string json) => new(json, Encoding.UTF8, "application/json");

    private static async Task<JsonElement> BodyOf(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    private async Task<JsonElement> CreateFriendGameAsync(HttpClient client)
    {
        var response = await client.PostAsync("/api/games", Json("""{ "mode": "VsFriend" }"""));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await BodyOf(response);
    }

    private static async Task AssertProblem(HttpResponseMessage response, HttpStatusCode status)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await BodyOf(response);
        Assert.Equal((int)status, problem.GetProperty("status").GetInt32());
    }

    // ---- Endpoints (success) ----

    [Fact]
    public async Task GA1_GA2_creating_a_game_gives_201_with_location_and_the_game_in_camel_case_with_string_enums()
    {
        var client = Client();

        var response = await client.PostAsync("/api/games", Json("""{ "mode": "VsBot", "difficulty": "Hard" }"""));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var game = await BodyOf(response);
        var id = game.GetProperty("id").GetGuid();
        Assert.Equal($"/api/games/{id}", response.Headers.Location?.OriginalString);
        Assert.Equal("VsBot", game.GetProperty("mode").GetString());
        Assert.Equal("Hard", game.GetProperty("difficulty").GetString());
        Assert.Equal("X", game.GetProperty("currentTurn").GetString());
        Assert.Equal("InProgress", game.GetProperty("status").GetString());
        Assert.Equal("Bot", game.GetProperty("playerO").GetProperty("kind").GetString());
        Assert.All(game.GetProperty("cells").EnumerateArray(), cell => Assert.Equal("None", cell.GetString()));
        Assert.Equal(9, game.GetProperty("cells").GetArrayLength());
    }

    [Fact]
    public async Task GA3_getting_a_game_gives_200_and_the_game()
    {
        var client = Client();
        var created = await CreateFriendGameAsync(client);

        var response = await client.GetAsync($"/api/games/{created.GetProperty("id").GetGuid()}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(created.GetProperty("id").GetGuid(), (await BodyOf(response)).GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task GA4_a_move_gives_200_with_accepted_and_the_game()
    {
        var client = Client();
        var id = (await CreateFriendGameAsync(client)).GetProperty("id").GetGuid();

        var response = await client.PostAsync($"/api/games/{id}/moves", Json("""{ "row": 1, "col": 1 }"""));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await BodyOf(response);
        Assert.True(body.GetProperty("accepted").GetBoolean());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("rejection").ValueKind);
        Assert.Equal("X", body.GetProperty("game").GetProperty("cells")[4].GetString());
    }

    [Fact]
    public async Task GA4_a_rejected_move_also_gives_200_with_the_reason()
    {
        var client = Client();
        var id = (await CreateFriendGameAsync(client)).GetProperty("id").GetGuid();
        await client.PostAsync($"/api/games/{id}/moves", Json("""{ "row": 1, "col": 1 }"""));

        var response = await client.PostAsync($"/api/games/{id}/moves", Json("""{ "row": 1, "col": 1 }"""));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await BodyOf(response);
        Assert.False(body.GetProperty("accepted").GetBoolean());
        Assert.Equal("CellOccupied", body.GetProperty("rejection").GetString());
    }

    [Fact]
    public async Task GA5_restarting_gives_200_and_an_empty_board()
    {
        var client = Client();
        var id = (await CreateFriendGameAsync(client)).GetProperty("id").GetGuid();
        await client.PostAsync($"/api/games/{id}/moves", Json("""{ "row": 1, "col": 1 }"""));

        var response = await client.PostAsync($"/api/games/{id}/restart", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.All((await BodyOf(response)).GetProperty("cells").EnumerateArray(), cell => Assert.Equal("None", cell.GetString()));
    }

    private static async Task<JsonElement> MoveAsync(HttpClient client, Guid id, int row, int col) =>
        (await BodyOf(await client.PostAsync($"/api/games/{id}/moves", Json($$"""{ "row": {{row}}, "col": {{col}} }"""))))
            .GetProperty("game");

    [Fact]
    public async Task WL5_a_won_game_carries_winningCells_in_the_move_answer_and_in_get_and_restart_clears_it()
    {
        var client = Client();
        var id = (await CreateFriendGameAsync(client)).GetProperty("id").GetGuid();
        foreach (var (r, c) in new[] { (0, 0), (1, 0), (0, 1), (1, 1) }) await MoveAsync(client, id, r, c);

        var inProgress = await BodyOf(await client.GetAsync($"/api/games/{id}"));
        Assert.Equal(JsonValueKind.Null, inProgress.GetProperty("winningCells").ValueKind);

        var won = await MoveAsync(client, id, 0, 2);
        Assert.Equal(new[] { 0, 1, 2 }, won.GetProperty("winningCells").EnumerateArray().Select(e => e.GetInt32()));

        var fetched = await BodyOf(await client.GetAsync($"/api/games/{id}"));
        Assert.Equal(new[] { 0, 1, 2 }, fetched.GetProperty("winningCells").EnumerateArray().Select(e => e.GetInt32()));

        var restarted = await BodyOf(await client.PostAsync($"/api/games/{id}/restart", null));
        Assert.Equal(JsonValueKind.Null, restarted.GetProperty("winningCells").ValueKind);
    }

    [Fact]
    public async Task GA6_resuming_the_bot_turn_gives_202_without_a_body()
    {
        var client = Client();
        var id = (await CreateFriendGameAsync(client)).GetProperty("id").GetGuid();

        var response = await client.PostAsync($"/api/games/{id}/bot-turn", null);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsStringAsync());
    }

    // ---- Input validation ----

    [Theory]
    [InlineData("{ not json")]
    [InlineData("")]
    public async Task GA7_a_body_that_is_not_json_or_missing_gives_400(string body)
    {
        var response = await Client().PostAsync("/api/games", Json(body));

        await AssertProblem(response, HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData("""{ "mode": "Banana" }""")]
    [InlineData("""{ "mode": "VsBot", "difficulty": "Easy" }""")]
    public async Task GA8_an_unknown_enum_value_gives_400(string body)
    {
        var response = await Client().PostAsync("/api/games", Json(body));

        await AssertProblem(response, HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GA9_a_missing_mode_gives_400()
    {
        var response = await Client().PostAsync("/api/games", Json("""{ "difficulty": "Hard" }"""));

        await AssertProblem(response, HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData("""{ "row": 1 }""")]
    [InlineData("""{ "row": 1.5, "col": 0 }""")]
    [InlineData("""{ "row": "one", "col": 0 }""")]
    public async Task GA9_GA10_a_move_with_a_missing_or_non_whole_row_or_col_gives_400(string body)
    {
        var client = Client();
        var id = (await CreateFriendGameAsync(client)).GetProperty("id").GetGuid();

        var response = await client.PostAsync($"/api/games/{id}/moves", Json(body));

        await AssertProblem(response, HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GA11_an_id_that_is_not_a_guid_gives_404()
    {
        var response = await Client().GetAsync("/api/games/banana");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GA12_an_off_board_move_reaches_the_game_and_is_rejected_with_200()
    {
        var client = Client();
        var id = (await CreateFriendGameAsync(client)).GetProperty("id").GetGuid();

        var response = await client.PostAsync($"/api/games/{id}/moves", Json("""{ "row": 5, "col": 7 }"""));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("OutOfBounds", (await BodyOf(response)).GetProperty("rejection").GetString());
    }

    // ---- Error mapping ----

    [Fact]
    public async Task GA13_an_unknown_game_gives_404_problem_details()
    {
        var response = await Client().GetAsync($"/api/games/{Guid.NewGuid()}");

        await AssertProblem(response, HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GA14_a_game_changed_by_someone_else_gives_409_problem_details()
    {
        var repository = new MockGameRepository { ThrowOnUpdate = null };
        var game = repository.Seed(MockGameRepository.NewFriendGame());
        repository.ThrowOnUpdate = new GameConcurrencyException(game.Id);
        _app.WithServices(services => services.AddSingleton<IGameRepository>(repository));

        var response = await Client().PostAsync($"/api/games/{game.Id.Value}/moves", Json("""{ "row": 1, "col": 1 }"""));

        await AssertProblem(response, HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task GA15_an_invalid_request_from_a_use_case_gives_400_problem_details()
    {
        var response = await Client().PostAsync("/api/games", Json("""{ "mode": "VsBot" }"""));   // no difficulty

        await AssertProblem(response, HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GA16_a_normal_game_without_a_gemini_key_gives_503_problem_details()
    {
        var response = await Client().PostAsync("/api/games", Json("""{ "mode": "VsBot", "difficulty": "Normal" }"""));

        await AssertProblem(response, HttpStatusCode.ServiceUnavailable);
    }

    [Fact]
    public async Task GA17_an_unexpected_error_gives_500_without_internal_details()
    {
        var repository = new MockGameRepository { ThrowOnGet = new InvalidOperationException("secret-internal-detail") };
        _app.WithServices(services => services.AddSingleton<IGameRepository>(repository));

        var response = await Client().GetAsync($"/api/games/{Guid.NewGuid()}");

        await AssertProblem(response, HttpStatusCode.InternalServerError);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("secret-internal-detail", body);
        Assert.DoesNotContain("InvalidOperationException", body);
        Assert.DoesNotContain(" at ", body);                              // no stack trace
    }
}
