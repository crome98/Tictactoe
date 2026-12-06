using System.Net;
using System.Text.Json;
using Tictactoe.Application.Common.Interfaces;
using Tictactoe.Domain.Games;
using Tictactoe.Infrastructure.Bots.Gemini;
using Tictactoe.Infrastructure.IntegrationTests.Mocks;

namespace Tictactoe.Infrastructure.IntegrationTests.Bots;

/// <summary>docs/acceptance-criteria/GeminiBotStrategy.md — never calls the real Gemini.</summary>
public class GeminiBotStrategyTests
{
    private const string Key = "test-key-0123456789";

    private readonly MockHttpMessageHandler _http = new();
    private readonly MockLogger<GeminiBotStrategy> _logger = new();

    private IBotStrategy Gemini(string? apiKey = Key, string baseUrl = "https://generativelanguage.googleapis.com/v1/",
        string model = "gemini-3.5-flash-lite", double timeoutSeconds = 10) =>
        new GeminiBotStrategy(new MockHttpClientFactory(_http),
            new GeminiOptions { ApiKey = apiKey, BaseUrl = baseUrl, Model = model, TimeoutSeconds = timeoutSeconds },
            _logger);

    /// <summary>X at (0,0) and (1,1), O at (0,2); O (the bot) to move.</summary>
    private static readonly Board SomeBoard = Board.Empty
        .With(new Position(0, 0), Marker.X).With(new Position(0, 2), Marker.O).With(new Position(1, 1), Marker.X);

    private static BotTurnContext Context(params RejectedAttempt[] rejections) =>
        new(SomeBoard, Marker.O, SomeBoard.EmptyPositions(), rejections);

    /// <summary>A completed interaction whose model output is the given text.</summary>
    private static string Completed(string text) => JsonSerializer.Serialize(new
    {
        id = "interaction-1",
        status = "completed",
        steps = new object[]
        {
            new { type = "user_input", content = new[] { new { type = "text", text = "prompt" } } },
            new { type = "model_output", content = new[] { new { type = "text", text } } },
        },
    });

    private static string Error(string code) => JsonSerializer.Serialize(new { error = new { code, message = "Something went wrong" } });

    private JsonElement SentBody() => JsonDocument.Parse(Assert.Single(_http.Requests).Body).RootElement;

    private string SentInput() => SentBody().GetProperty("input").GetString()!;

    // ---- Availability ----

    [Fact]
    public void GM1_it_is_the_normal_strategy()
    {
        Assert.Equal(Difficulty.Normal, Gemini().Difficulty);
    }

    [Fact]
    public async Task GM2_it_is_available_when_a_key_is_configured_without_calling_gemini()
    {
        Assert.True(await Gemini().IsAvailableAsync());
        Assert.Empty(_http.Requests);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task GM2_it_is_unavailable_without_a_key(string? apiKey)
    {
        Assert.False(await Gemini(apiKey).IsAvailableAsync());
        Assert.Empty(_http.Requests);
    }

    [Fact]
    public async Task GM3_asked_without_a_key_it_fails_as_not_configured_without_a_request()
    {
        var result = await Gemini(apiKey: null).ChooseMoveAsync(Context());

        Assert.False(result.Succeeded);
        Assert.Contains("not configured", result.FailureReason);
        Assert.False(result.CanRetry);
        Assert.Empty(_http.Requests);
    }

    // ---- The request ----

    [Fact]
    public async Task GM4_GM14_one_request_goes_to_the_interactions_endpoint_with_the_configured_model()
    {
        _http.RepliesWith(HttpStatusCode.OK, Completed("""{"row": 1, "col": 0}"""));

        await Gemini(model: "gemini-test-model").ChooseMoveAsync(Context());

        var sent = Assert.Single(_http.Requests);
        Assert.Equal(HttpMethod.Post, sent.Method);
        Assert.Equal("https://generativelanguage.googleapis.com/v1/interactions", sent.Uri.ToString());
        Assert.Equal("gemini-test-model", SentBody().GetProperty("model").GetString());
    }

    [Fact]
    public async Task GM14_the_base_url_including_the_version_comes_from_the_settings()
    {
        _http.RepliesWith(HttpStatusCode.OK, Completed("""{"row": 1, "col": 0}"""));

        await Gemini(baseUrl: "https://gemini.example.test/v1beta/").ChooseMoveAsync(Context());

        Assert.Equal("https://gemini.example.test/v1beta/interactions", Assert.Single(_http.Requests).Uri.ToString());
    }

    [Fact]
    public async Task GM5_the_key_is_sent_in_the_header_and_never_in_the_url()
    {
        _http.RepliesWith(HttpStatusCode.OK, Completed("""{"row": 1, "col": 0}"""));

        await Gemini().ChooseMoveAsync(Context());

        var sent = Assert.Single(_http.Requests);
        Assert.Equal(Key, sent.Headers["x-goog-api-key"]);
        Assert.DoesNotContain(Key, sent.Uri.ToString());
        Assert.DoesNotContain(Key, sent.Body);
    }

    [Fact]
    public async Task GM6_the_prompt_states_the_board_the_bots_marker_and_the_legal_moves_counting_from_zero()
    {
        _http.RepliesWith(HttpStatusCode.OK, Completed("""{"row": 1, "col": 0}"""));

        await Gemini().ChooseMoveAsync(Context());

        var input = SentInput();
        Assert.Contains("X . O", input);                                  // row 0
        Assert.Contains(". X .", input);                                  // row 1
        Assert.Contains(". . .", input);                                  // row 2
        Assert.Contains("You play O", input);
        foreach (var move in SomeBoard.EmptyPositions())
            Assert.Contains($"({move.Row},{move.Col})", input);
        Assert.Contains("from 0", input);
    }

    [Fact]
    public async Task GM6_the_prompt_lists_every_move_rejected_earlier_in_this_turn_with_its_reason()
    {
        _http.RepliesWith(HttpStatusCode.OK, Completed("""{"row": 1, "col": 0}"""));

        await Gemini().ChooseMoveAsync(Context(
            new RejectedAttempt(new Position(1, 1), MoveRejection.CellOccupied),
            new RejectedAttempt(new Position(3, 5), MoveRejection.OutOfBounds)));

        var input = SentInput();
        Assert.Contains("(1,1) was rejected: cell occupied", input);
        Assert.Contains("(3,5) was rejected: out of bounds", input);
    }

    // ---- A prompt that teaches the game (GM-15 – GM-20) ----

    private async Task<string> PromptFor(BotTurnContext context)
    {
        _http.RepliesWith(HttpStatusCode.OK, Completed("""{"row": 1, "col": 0}"""));
        await Gemini().ChooseMoveAsync(context);
        return SentInput();
    }

    private static int At(string input, string text)
    {
        var index = input.IndexOf(text, StringComparison.OrdinalIgnoreCase);
        Assert.True(index >= 0, $"The prompt should contain \"{text}\" but does not:\n{input}");
        return index;
    }

    [Fact]
    public async Task GM15_the_prompt_states_the_rules_of_the_game_in_generic_words()
    {
        var input = await PromptFor(Context());

        Assert.Contains("3x3", input);                              // the board size, as before
        Assert.Contains("take turns", input, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("X moves first", input);
        Assert.Contains("wins when", input, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("whole row", input, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("whole column", input, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("whole diagonal", input, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("draw", input, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("board is full", input, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("ends", input, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GM15_the_rules_name_no_fixed_numbers_of_markers()
    {
        var input = await PromptFor(Context());

        Assert.DoesNotContain("three", input, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("3 in a", input, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("3 markers", input, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(Marker.O, "You play O", "Your opponent plays X")]
    [InlineData(Marker.X, "You play X", "Your opponent plays O")]
    public async Task GM16_the_prompt_says_which_marker_the_bot_plays_and_which_the_opponent_plays(Marker bot, string you, string opponent)
    {
        var input = await PromptFor(new BotTurnContext(SomeBoard, bot, SomeBoard.EmptyPositions(), []));

        Assert.Contains(you, input);
        Assert.Contains(opponent, input);
    }

    [Fact]
    public async Task GM17_the_prompt_states_the_goal_win_then_do_not_lose_then_draw()
    {
        var input = await PromptFor(Context());

        var goal = At(input, "Your goal");
        Assert.True(At(input, "win") > 0);
        Assert.True(input.IndexOf("avoid losing", goal, StringComparison.OrdinalIgnoreCase) > goal, "the goal should say to avoid losing");
        Assert.True(input.IndexOf("draw", goal, StringComparison.OrdinalIgnoreCase) > input.IndexOf("avoid losing", goal, StringComparison.OrdinalIgnoreCase),
            "a draw comes after not losing");
    }

    [Fact]
    public async Task GM18_the_rules_come_first_then_the_goal_then_the_current_game_then_the_request()
    {
        var input = await PromptFor(Context(new RejectedAttempt(new Position(1, 1), MoveRejection.CellOccupied)));

        var order = new[]
        {
            At(input, "3x3"),                    // the rules start with the board size
            At(input, "wins when"),
            At(input, "Your goal"),
            At(input, "You play O"),             // the current game
            At(input, "Your opponent plays X"),
            At(input, "X . O"),                  // the board
            At(input, "Legal moves"),
            At(input, "was rejected"),           // this turn's rejections belong to the current game
            At(input, "Answer with"),            // the request
        };

        Assert.Equal(order.OrderBy(i => i), order);
    }

    [Fact]
    public async Task GM19_the_prompt_still_ends_by_asking_for_the_row_and_col_of_one_legal_move()
    {
        var input = await PromptFor(Context());

        Assert.EndsWith("Answer with the row and col of one legal move.", input);
        Assert.Contains("Legal moves", input);
        Assert.Contains("from 0", input);
    }

    [Fact]
    public async Task GM18_the_prompt_gives_no_advice_and_no_hints_about_this_board()
    {
        // X can win at (2,2) here, and O (the bot) would have to block it: the prompt must not say so.
        var input = await PromptFor(Context());

        foreach (var advice in new[] { "block", "threat", "you can win", "winning move", "centre", "center", "corner", "strategy", "tips", "should" })
            Assert.DoesNotContain(advice, input, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GM20_the_prompt_stays_short()
    {
        var input = await PromptFor(Context(
            new RejectedAttempt(new Position(1, 1), MoveRejection.CellOccupied),
            new RejectedAttempt(new Position(3, 5), MoveRejection.OutOfBounds)));

        Assert.True(input.Length < 1500, $"The prompt has {input.Length} characters.");
    }

    [Fact]
    public async Task GM19_the_longer_prompt_still_never_contains_the_key_or_anything_from_earlier_calls()
    {
        var gemini = Gemini();
        _http.RepliesWith(HttpStatusCode.OK, Completed("""{"row": 1, "col": 1}"""));
        await gemini.ChooseMoveAsync(Context(new RejectedAttempt(new Position(1, 1), MoveRejection.CellOccupied)));
        await gemini.ChooseMoveAsync(Context());

        var second = JsonDocument.Parse(_http.Requests.Last().Body).RootElement.GetProperty("input").GetString()!;
        Assert.DoesNotContain(Key, second);
        Assert.DoesNotContain("rejected", second, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GM7_each_request_stands_alone_and_is_not_stored_by_gemini()
    {
        var gemini = Gemini();
        _http.RepliesWith(HttpStatusCode.OK, Completed("""{"row": 1, "col": 1}"""));
        await gemini.ChooseMoveAsync(Context(new RejectedAttempt(new Position(1, 1), MoveRejection.CellOccupied)));
        await gemini.ChooseMoveAsync(Context());

        var second = JsonDocument.Parse(_http.Requests.Last().Body).RootElement;
        Assert.DoesNotContain("rejected", second.GetProperty("input").GetString());
        Assert.False(second.GetProperty("store").GetBoolean());
        Assert.False(second.TryGetProperty("previous_interaction_id", out _));
    }

    [Fact]
    public async Task GM8_GM14_the_request_asks_for_json_with_whole_number_row_and_col()
    {
        _http.RepliesWith(HttpStatusCode.OK, Completed("""{"row": 1, "col": 0}"""));

        await Gemini().ChooseMoveAsync(Context());

        var format = SentBody().GetProperty("response_format");
        Assert.Equal("text", format.GetProperty("type").GetString());
        Assert.Equal("application/json", format.GetProperty("mime_type").GetString());
        var schema = format.GetProperty("schema");
        Assert.Equal("object", schema.GetProperty("type").GetString());
        Assert.Equal("integer", schema.GetProperty("properties").GetProperty("row").GetProperty("type").GetString());
        Assert.Equal("integer", schema.GetProperty("properties").GetProperty("col").GetProperty("type").GetString());
        Assert.Equal(["row", "col"], schema.GetProperty("required").EnumerateArray().Select(e => e.GetString()));
    }

    // ---- The reply ----

    [Fact]
    public async Task GM9_a_reply_with_whole_numbers_is_a_success_with_that_position()
    {
        _http.RepliesWith(HttpStatusCode.OK, Completed("""{"row": 2, "col": 1}"""));

        var result = await Gemini().ChooseMoveAsync(Context());

        Assert.Equal(new Position(2, 1), result.Position);
    }

    [Fact]
    public async Task GM9_an_illegal_or_off_board_move_is_still_a_success_the_game_judges_it()
    {
        _http.RepliesWith(HttpStatusCode.OK, Completed("""{"row": 5, "col": 7}"""));

        var result = await Gemini().ChooseMoveAsync(Context());

        Assert.Equal(new Position(5, 7), result.Position);
    }

    [Theory]
    [InlineData(HttpStatusCode.RequestTimeout, "deadline_exceeded")]
    [InlineData(HttpStatusCode.TooManyRequests, "rate_limit_exceeded")]
    [InlineData(HttpStatusCode.InternalServerError, "api_error")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "service_unavailable")]
    [InlineData(HttpStatusCode.GatewayTimeout, "deadline_exceeded")]
    public async Task GM10_an_error_google_says_to_retry_fails_with_status_and_code_and_may_be_retried(HttpStatusCode status, string code)
    {
        _http.RepliesWith(status, Error(code));

        var result = await Gemini().ChooseMoveAsync(Context());

        Assert.False(result.Succeeded);
        Assert.True(result.CanRetry);
        Assert.Contains(((int)status).ToString(), result.FailureReason);
        Assert.Contains(code, result.FailureReason);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, "safety")]
    [InlineData(HttpStatusCode.BadRequest, "invalid_request")]
    [InlineData(HttpStatusCode.Unauthorized, "authentication")]
    [InlineData(HttpStatusCode.PaymentRequired, "payment_required")]
    [InlineData(HttpStatusCode.Forbidden, "permission_denied")]
    [InlineData(HttpStatusCode.NotFound, "model_not_found")]
    public async Task GM10_a_client_error_fails_with_status_and_code_and_is_not_retried(HttpStatusCode status, string code)
    {
        _http.RepliesWith(status, Error(code));

        var result = await Gemini().ChooseMoveAsync(Context());

        Assert.False(result.Succeeded);
        Assert.False(result.CanRetry);
        Assert.Contains(((int)status).ToString(), result.FailureReason);
        Assert.Contains(code, result.FailureReason);
    }

    [Fact]
    public async Task GM10_an_error_without_a_readable_body_still_fails_with_the_status()
    {
        _http.RepliesWith(HttpStatusCode.BadGateway, "<html>bad gateway</html>");

        var result = await Gemini().ChooseMoveAsync(Context());

        Assert.False(result.Succeeded);
        Assert.True(result.CanRetry);
        Assert.Contains("502", result.FailureReason);
    }

    [Fact]
    public async Task GM10_a_network_failure_fails_and_may_be_retried()
    {
        _http.Throws(new HttpRequestException("connection refused"));

        var result = await Gemini().ChooseMoveAsync(Context());

        Assert.False(result.Succeeded);
        Assert.True(result.CanRetry);
    }

    [Theory]
    [InlineData("failed")]
    [InlineData("incomplete")]
    [InlineData("in_progress")]
    public async Task GM10_a_reply_whose_status_is_not_completed_fails_and_may_be_retried(string status)
    {
        _http.RepliesWith(HttpStatusCode.OK, JsonSerializer.Serialize(new { status, steps = Array.Empty<object>() }));

        var result = await Gemini().ChooseMoveAsync(Context());

        Assert.False(result.Succeeded);
        Assert.True(result.CanRetry);
        Assert.Contains(status, result.FailureReason);
    }

    public static TheoryData<string> UnreadableReplies =>
    [
        "not json at all",
        """{"status": "completed"}""",                                    // no steps
        """{"status": "completed", "steps": []}""",                       // no model output
        Completed("I think (1,0) is best"),                               // text, not JSON
        Completed("""{"row": 1}"""),                                      // col missing
        Completed("""{"row": 1.5, "col": 0}"""),                          // not a whole number
        Completed("""{"row": "one", "col": 0}"""),                        // not a number
    ];

    [Theory]
    [MemberData(nameof(UnreadableReplies))]
    public async Task GM10_a_reply_that_cannot_be_read_fails_and_may_be_retried(string reply)
    {
        _http.RepliesWith(HttpStatusCode.OK, reply);

        var result = await Gemini().ChooseMoveAsync(Context());

        Assert.False(result.Succeeded);
        Assert.True(result.CanRetry);
    }

    [Fact]
    public async Task GM11_a_reply_slower_than_the_timeout_fails_as_timeout_and_may_be_retried()
    {
        _http.Hangs();

        var result = await Gemini(timeoutSeconds: 0.1).ChooseMoveAsync(Context());

        Assert.False(result.Succeeded);
        Assert.True(result.CanRetry);
        Assert.Contains("timeout", result.FailureReason);
    }

    [Fact]
    public async Task GM12_a_cancellation_by_the_caller_is_passed_on()
    {
        _http.Hangs();
        using var cancel = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Gemini(timeoutSeconds: 30).ChooseMoveAsync(Context(), cancel.Token));
    }

    [Fact]
    public async Task GM13_the_key_never_appears_in_a_failure_reason_or_a_log_message()
    {
        var reasons = new List<string?>();
        var replies = new Action[]
        {
            () => _http.RepliesWith(HttpStatusCode.Unauthorized, JsonSerializer.Serialize(new { error = new { code = "authentication", message = $"API key {Key} is invalid" } })),
            () => _http.RepliesWith(HttpStatusCode.TooManyRequests, Error("rate_limit_exceeded")),
            () => _http.RepliesWith(HttpStatusCode.OK, Completed("nonsense")),
            () => _http.Throws(new HttpRequestException($"failed for key {Key}")),
        };

        foreach (var reply in replies)
        {
            reply();
            reasons.Add((await Gemini().ChooseMoveAsync(Context())).FailureReason);
        }

        Assert.All(reasons, reason => Assert.DoesNotContain(Key, reason));
        Assert.All(_logger.Entries, e => Assert.DoesNotContain(Key, e.Message + e.Exception));
    }
}
