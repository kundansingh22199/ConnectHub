
using ConnectHub.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using System.Collections.Concurrent;
using System.Security.Claims;

namespace ConnectHub.Web.Hubs
{
    [Authorize]
    public class PresenceHub : Hub
    {
        private readonly IChatService _chatService;

        // Ek user ke multiple browser tabs/connections track karne ke liye
        private static readonly ConcurrentDictionary<int,
            ConcurrentDictionary<string, byte>> Connections = new();

        public PresenceHub(IChatService chatService)
        {
            _chatService = chatService;
        }

        public override async Task OnConnectedAsync()
        {
            int userId = GetCurrentUserId();

            var userConnections = Connections.GetOrAdd(
                userId,
                _ => new ConcurrentDictionary<string, byte>());

            bool isFirstConnection =
                userConnections.IsEmpty;

            userConnections.TryAdd(Context.ConnectionId, 0);

            if (isFirstConnection)
            {
                await _chatService.UpdateUserOnlineStatusAsync(userId, true);

                await Clients.All.SendAsync(
                    "UserStatusChanged",
                    userId,
                    true,
                    (DateTime?)null);
            }

            // Send the current online-user snapshot to every newly connected page.
            // Without this, a page opened after another user came online can keep
            // showing the stale server-rendered Offline status until the next event.
            foreach (var onlineUserId in Connections.Keys)
            {
                await Clients.Caller.SendAsync(
                    "UserStatusChanged",
                    onlineUserId,
                    true,
                    (DateTime?)null);
            }

            await base.OnConnectedAsync();
        }

        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            int userId = GetCurrentUserId();

            if (Connections.TryGetValue(userId, out var userConnections))
            {
                userConnections.TryRemove(Context.ConnectionId, out _);

                if (userConnections.IsEmpty &&
                    Connections.TryRemove(userId, out _))
                {
                    await _chatService.UpdateUserOnlineStatusAsync(
                        userId, false);

                    await Clients.All.SendAsync(
                        "UserStatusChanged",
                        userId,
                        false,
                        DateTime.UtcNow);
                }
            }

            await base.OnDisconnectedAsync(exception);
        }

        private int GetCurrentUserId()
        {
            string? value = Context.User?.FindFirst(
                ClaimTypes.NameIdentifier)?.Value;

            if (!int.TryParse(value, out int userId))
                throw new HubException("User authentication failed.");

            return userId;
        }
    }
}
