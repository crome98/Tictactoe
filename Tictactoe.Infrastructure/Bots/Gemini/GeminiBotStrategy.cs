using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Tictactoe.Application.Common.Interfaces;
using Tictactoe.Domain.Games;

namespace Tictactoe.Infrastructure.Bots.Gemini;

/// <summary>
/// The Normal bot: asks Gemini through the Interactions API (POST {BaseUrl}interactions) with plain HttpClient
/// (from IHttpClientFactory, so connections are recycled although the strategy is a singleton).
/// Anti-corruption layer: everything Gemini-specific stays in this folder. Expected failures are returned,
/// never thrown, and marked retryable or not following Google's advice (retry 408, 429, 5xx; not other 4xx).
/// Reasons and logs never contain the API key or text that came from Gemini or an exception.
/// Acceptance criteria: docs/acceptance-criteria/GeminiBotStrategy.md.
/// </summary>
internal sealed class GeminiBotStrategy(IHttpClientFactory httpClients, GeminiOptions options, ILogger<GeminiBotStrategy> logger) : IBotStrategy
{
    /// <summary>Named HttpClient; created per call because this strategy lives as long as the app (singleton).</summary>
    public const string HttpClientName = "Gemini";

    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    private static readonly JsonElement MoveSchema = JsonDocument.Parse("""
        {
          "type": "object",
          "properties": { "row": { "type": "integer" }, "col": { "type": "integer" } },
          "required": ["row", "col"]
        }
        """).RootElement;

    public Difficulty Difficulty => Difficulty.Normal;

    private bool HasKey => !string.IsNullOrWhiteSpace(options.ApiKey);

    public Task<bool> IsAvailableAsync(CancellationToken cancellationToken = default) => Task.FromResult(HasKey);

    public async Task<BotMoveResult> ChooseMoveAsync(BotTurnContext context, CancellationToken cancellationToken = default)
    {
        if (!HasKey)
            return Fail("Gemini not configured", canRetry: false);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(options.TimeoutSeconds));

        try
        {
            using var http = httpClients.CreateClient(HttpClientName);
            using var request = BuildRequest(context);
            using var response = await http.SendAsync(request, timeout.Token);
            var body = await response.Content.ReadAsStringAsync(timeout.Token);

            return response.IsSuccessStatusCode ? ReadMove(body) : FromErrorStatus(response.StatusCode, body);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Fail("Gemini timeout", canRetry: true);
        }
        catch (HttpRequestException ex)
        {
            return Fail($"Gemini network error ({ex.GetType().Name})", canRetry: true);
        }
    }

    private HttpRequestMessage BuildRequest(BotTurnContext context)
    {
        var baseUrl = options.BaseUrl.EndsWith('/') ? options.BaseUrl : options.BaseUrl + "/";
        var request = new HttpRequestMessage(HttpMethod.Post, new Uri(new Uri(baseUrl), "interactions"))
        {
            Content = JsonContent.Create(
                new InteractionRequest(options.Model, GeminiPrompt.Build(context), Store: false,
                    new TextResponseFormat("text", "application/json", MoveSchema)),
                options: Json),
        };
        request.Headers.TryAddWithoutValidation("x-goog-api-key", options.ApiKey);
        return request;
    }

    /// <summary>Reads {row, col} from the model_output step of a completed interaction.</summary>
    private BotMoveResult ReadMove(string body)
    {
        try
        {
            using var reply = JsonDocument.Parse(body);
            var root = reply.RootElement;

            var status = root.TryGetProperty("status", out var s) && s.ValueKind == JsonValueKind.String ? s.GetString() : null;
            if (status != "completed")
                return Fail($"Gemini status {status ?? "missing"}", canRetry: true);

            var text = ModelOutputText(root);
            if (string.IsNullOrWhiteSpace(text))
                return Fail("Gemini reply unreadable (no model output)", canRetry: true);

            using var move = JsonDocument.Parse(text);
            if (move.RootElement.ValueKind == JsonValueKind.Object
                && TryWholeNumber(move.RootElement, "row", out var row)
                && TryWholeNumber(move.RootElement, "col", out var col))
                return BotMoveResult.Success(new Position(row, col));

            return Fail("Gemini reply unreadable (row and col must be whole numbers)", canRetry: true);
        }
        catch (JsonException)
        {
            return Fail("Gemini reply unreadable (not JSON)", canRetry: true);
        }
    }

    private static string? ModelOutputText(JsonElement root)
    {
        if (!root.TryGetProperty("steps", out var steps) || steps.ValueKind != JsonValueKind.Array)
            return null;

        var texts = steps.EnumerateArray()
            .Where(step => step.TryGetProperty("type", out var t) && t.ValueKind == JsonValueKind.String && t.GetString() == "model_output")
            .Where(step => step.TryGetProperty("content", out var c) && c.ValueKind == JsonValueKind.Array)
            .SelectMany(step => step.GetProperty("content").EnumerateArray())
            .Where(part => part.TryGetProperty("text", out var t) && t.ValueKind == JsonValueKind.String)
            .Select(part => part.GetProperty("text").GetString());

        return string.Concat(texts);
    }

    private static bool TryWholeNumber(JsonElement move, string name, out int value)
    {
        value = 0;
        return move.TryGetProperty(name, out var e) && e.ValueKind == JsonValueKind.Number && e.TryGetInt32(out value);
    }

    /// <summary>Google: retry 408, 429 and 5xx; do not retry other client errors (a safety block is a 400).</summary>
    private BotMoveResult FromErrorStatus(HttpStatusCode status, string body)
    {
        var code = ErrorCode(body);
        var number = (int)status;
        var canRetry = number is 408 or 429 or >= 500;
        return Fail(code is null ? $"Gemini error {number}" : $"Gemini error {number} {code}", canRetry);
    }

    /// <summary>The snake_case code from {"error": {"code": …}}; Gemini's message is never used (it may echo input).</summary>
    private static string? ErrorCode(string body)
    {
        try
        {
            using var error = JsonDocument.Parse(body);
            if (error.RootElement.ValueKind == JsonValueKind.Object
                && error.RootElement.TryGetProperty("error", out var e) && e.ValueKind == JsonValueKind.Object
                && e.TryGetProperty("code", out var c) && c.ValueKind == JsonValueKind.String)
            {
                var code = c.GetString()!;
                return code.All(ch => char.IsAsciiLetterLower(ch) || char.IsAsciiDigit(ch) || ch == '_') ? code : null;
            }
        }
        catch (JsonException) { }
        return null;
    }

    private BotMoveResult Fail(string reason, bool canRetry)
    {
        logger.LogWarning("Gemini move failed: {Reason} (retry: {CanRetry})", reason, canRetry);
        return BotMoveResult.Failed(reason, canRetry);
    }

    private sealed record InteractionRequest(string Model, string Input, bool Store, TextResponseFormat ResponseFormat);

    private sealed record TextResponseFormat(string Type, string MimeType, JsonElement Schema);
}
