using Microsoft.AspNetCore.SignalR;

namespace Tictactoe.Api.Realtime;

/// <summary>
/// Push channel for game updates. A client joins a game's group to receive its GameUpdated events.
/// Groups belong to a connection: after a reconnect the client must join again (GH-9, GH-10).
/// Contract: docs/acceptance-criteria/GameHub.md.
/// </summary>
public sealed class GameHub : Hub
{
    public const string Path = "/hubs/game";

    public static string GroupFor(Guid gameId) => $"game-{gameId}";

    /// <summary>Start receiving this game's updates. Safe to call again; unknown IDs are harmless (GH-8).</summary>
    public Task JoinGame(Guid gameId) => Groups.AddToGroupAsync(Context.ConnectionId, GroupFor(gameId));

    /// <summary>Stop receiving this game's updates (also happens on disconnect).</summary>
    public Task LeaveGame(Guid gameId) => Groups.RemoveFromGroupAsync(Context.ConnectionId, GroupFor(gameId));
}
