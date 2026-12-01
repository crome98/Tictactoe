using System.Collections.Concurrent;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;

namespace Tictactoe.Api.FunctionalTests.Realtime;

/// <summary>docs/acceptance-criteria/GameHub.md — bot games use Hard (Minimax), so Gemini is never involved.</summary>
public sealed class GameHubTests : IAsyncDisposable
{
    private readonly TestApp _app = new();
    private readonly List<HubConnection> _connections = new();

    public async ValueTask DisposeAsync()
    {
        foreach (var connection in _connections) await connection.DisposeAsync();
        _app.Dispose();
    }

    /// <summary>A started hub connection whose GameUpdated pushes are collected.</summary>
    private async Task<(HubConnection Hub, ConcurrentQueue<JsonElement> Pushes)> ConnectAsync()
    {
        var hub = new HubConnectionBuilder()
            .WithUrl(new Uri(_app.Server.BaseAddress, "/hubs/game"), options =>
            {
                options.Transports = HttpTransportType.LongPolling;
                options.HttpMessageHandlerFactory = _ => _app.Server.CreateHandler();
            })
            .Build();
        var pushes = new ConcurrentQueue<JsonElement>();
        hub.On<JsonElement>("GameUpdated", message => pushes.Enqueue(message));
        await hub.StartAsync();
        _connections.Add(hub);
        return (hub, pushes);
    }

    private async Task<Guid> CreateHardBotGameAsync(HttpClient client)
    {
        var response = await client.PostAsync("/api/games",
            new StringContent("""{ "mode": "VsBot", "difficulty": "Hard" }""", Encoding.UTF8, "application/json"));
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static Task MoveAsync(HttpClient client, Guid id) =>
        client.PostAsync($"/api/games/{id}/moves", new StringContent("""{ "row": 1, "col": 1 }""", Encoding.UTF8, "application/json"));

    /// <summary>Long enough for a push that was going to arrive to have arrived.</summary>
    private static Task Settle() => Task.Delay(500);

    [Fact]
    public async Task GH1_GH2_GH4_GH5_a_joined_client_receives_the_bots_move_in_the_rest_json_shape()
    {
        var client = _app.CreateClient();
        var id = await CreateHardBotGameAsync(client);
        var (hub, pushes) = await ConnectAsync();
        await hub.InvokeAsync("JoinGame", id);

        await MoveAsync(client, id);

        await Eventually.TrueAsync(() => !pushes.IsEmpty, "the bot's move to be pushed");
        var message = Assert.Single(pushes);
        Assert.False(message.GetProperty("usedFallback").GetBoolean());
        var game = message.GetProperty("game");
        Assert.Equal(id, game.GetProperty("id").GetGuid());
        Assert.False(game.GetProperty("isBotTurn").GetBoolean());
        Assert.Equal("X", game.GetProperty("currentTurn").GetString());
        Assert.Equal(1, game.GetProperty("cells").EnumerateArray().Count(c => c.GetString() == "O"));
    }

    [Fact]
    public async Task GH6_a_client_watching_another_game_receives_nothing()
    {
        var client = _app.CreateClient();
        var played = await CreateHardBotGameAsync(client);
        var other = await CreateHardBotGameAsync(client);
        var (watcher, watcherPushes) = await ConnectAsync();
        var (bystander, bystanderPushes) = await ConnectAsync();
        await watcher.InvokeAsync("JoinGame", played);
        await bystander.InvokeAsync("JoinGame", other);

        await MoveAsync(client, played);

        await Eventually.TrueAsync(() => !watcherPushes.IsEmpty, "the watcher to get the push");
        await Settle();
        Assert.Empty(bystanderPushes);
    }

    [Fact]
    public async Task GH3_GH7_a_client_that_left_the_game_receives_nothing()
    {
        var client = _app.CreateClient();
        var id = await CreateHardBotGameAsync(client);
        var (stayer, stayerPushes) = await ConnectAsync();
        var (leaver, leaverPushes) = await ConnectAsync();
        await stayer.InvokeAsync("JoinGame", id);
        await leaver.InvokeAsync("JoinGame", id);
        await leaver.InvokeAsync("LeaveGame", id);

        await MoveAsync(client, id);

        await Eventually.TrueAsync(() => !stayerPushes.IsEmpty, "the client still watching to get the push");
        await Settle();
        Assert.Empty(leaverPushes);
    }

    [Fact]
    public async Task GH8_joining_an_unknown_game_is_allowed()
    {
        var (hub, _) = await ConnectAsync();

        var error = await Record.ExceptionAsync(() => hub.InvokeAsync("JoinGame", Guid.NewGuid()));

        Assert.Null(error);
    }

    [Fact]
    public async Task GH9_joining_twice_still_delivers_each_push_once()
    {
        var client = _app.CreateClient();
        var id = await CreateHardBotGameAsync(client);
        var (hub, pushes) = await ConnectAsync();
        await hub.InvokeAsync("JoinGame", id);
        await hub.InvokeAsync("JoinGame", id);

        await MoveAsync(client, id);

        await Eventually.TrueAsync(() => !pushes.IsEmpty, "the push");
        await Settle();
        Assert.Single(pushes);
    }

    [Fact]
    public async Task GH10_a_new_connection_after_reconnecting_receives_pushes_once_it_joins_again()
    {
        var client = _app.CreateClient();
        var id = await CreateHardBotGameAsync(client);
        var (before, _) = await ConnectAsync();
        await before.InvokeAsync("JoinGame", id);
        await before.StopAsync();                                         // the connection breaks

        var (after, pushes) = await ConnectAsync();                       // a reconnect is a new connection
        await after.InvokeAsync("JoinGame", id);
        await MoveAsync(client, id);

        await Eventually.TrueAsync(() => !pushes.IsEmpty, "the push on the new connection");
    }
}
