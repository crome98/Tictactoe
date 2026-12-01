using System.Net;
using System.Text.Json;

namespace Tictactoe.Api.FunctionalTests.Bots;

/// <summary>docs/acceptance-criteria/GetBots.md (BA-1, BA-2)</summary>
public class BotsApiTests
{
    private static async Task<(HttpStatusCode Status, JsonElement Body)> GetBotsAsync(TestApp app)
    {
        var response = await app.CreateClient().GetAsync("/api/bots");
        return (response.StatusCode, JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement);
    }

    private static (string Difficulty, bool Available)[] Entries(JsonElement body) =>
        body.EnumerateArray()
            .Select(e => (e.GetProperty("difficulty").GetString()!, e.GetProperty("available").GetBoolean()))
            .ToArray();

    [Fact]
    public async Task BA1_without_a_key_normal_is_unavailable_and_hard_available()
    {
        using var app = new TestApp();

        var (status, body) = await GetBotsAsync(app);

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal([("Normal", false), ("Hard", true)], Entries(body));
    }

    [Fact]
    public async Task BA2_with_a_key_normal_is_available()
    {
        using var app = new TestApp().WithEnvFile("Gemini__ApiKey=test-key-0123456789");

        var (_, body) = await GetBotsAsync(app);

        Assert.Equal([("Normal", true), ("Hard", true)], Entries(body));
    }
}
