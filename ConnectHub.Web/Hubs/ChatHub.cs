
using ConnectHub.Application.Interfaces;
using ConnectHub.Infrastructure.Data;
using ConnectHub.Web.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using System.Security.Claims;

namespace ConnectHub.Web.Hubs
{
    [Authorize]
    public class ChatHub : Hub
    {
        private readonly IChatService _chatService;
        private readonly ApplicationDbContext _db;
        private readonly PushNotificationService _pushNotifications;

        public ChatHub(
            IChatService chatService,
            ApplicationDbContext db,
            PushNotificationService pushNotifications)
        {
            _chatService = chatService;
            _db = db;
            _pushNotifications = pushNotifications;
        }

        // Automatically join the logged-in user's personal group

        public override async Task OnConnectedAsync()
        {
            int userId = GetCurrentUserId();

            // Join personal user group
            await Groups.AddToGroupAsync(
                Context.ConnectionId,
                GetUserGroupName(userId));

            // Get all conversations of logged-in user
            var conversations =
                await _chatService.GetConversationsAsync(userId);

            // Mark previously received pending messages as Delivered
            foreach (var conversation in conversations)
            {
                // Keep this connection in all conversation groups so the chat list
                // receives typing, delivered and seen events without opening a chat.
                await Groups.AddToGroupAsync(Context.ConnectionId, GetGroupName(conversation.Id));

                await _chatService.MarkMessagesAsDeliveredAsync(conversation.Id, userId);

                await Clients.Group(GetGroupName(conversation.Id))
                    .SendAsync("MessagesDelivered", userId, conversation.Id);
            }

            await base.OnConnectedAsync();
        }


        // Join a conversation
        public async Task JoinConversation(int conversationId)
        {
            int userId = GetCurrentUserId();

            if (conversationId <= 0)
                throw new HubException("Invalid conversation.");

            bool isParticipant =
                await _chatService.IsParticipantAsync(
                    conversationId, userId);

            if (!isParticipant)
                throw new HubException(
                    "You are not a member of this conversation.");

            await Groups.AddToGroupAsync(
                Context.ConnectionId,
                GetGroupName(conversationId));
        }

        // Leave a conversation
        public async Task LeaveConversation(int conversationId)
        {
            int userId = GetCurrentUserId();

            bool isParticipant =
                await _chatService.IsParticipantAsync(
                    conversationId, userId);

            if (!isParticipant)
                throw new HubException("Access denied.");

            await Groups.RemoveFromGroupAsync(
                Context.ConnectionId,
                GetGroupName(conversationId));
        }

        // Send message to sender and receiver user groups
        public async Task SendMessage(
            int conversationId,
            string content)
        {
            int senderId = GetCurrentUserId();

            if (conversationId <= 0)
                throw new HubException("Invalid conversation.");

            if (string.IsNullOrWhiteSpace(content))
                throw new HubException("Message cannot be empty.");

            if (content.Length > 5000)
                throw new HubException("Message is too long.");

            var message = await _chatService.SendMessageAsync(
                conversationId,
                senderId,
                content);

            if (message == null)
                throw new HubException("Message could not be sent.");

            // Notify sender's all connected devices/pages
            await Clients.Group(GetUserGroupName(senderId))
                .SendAsync("ReceiveMessage", message);

            // Find the other participant in one-to-one conversation
            var conversations =
                await _chatService.GetConversationsAsync(senderId);

            var conversation = conversations
                .FirstOrDefault(x => x.Id == conversationId);

            if (conversation == null)
                return;

            if (conversation.OtherUserId.HasValue)
            {
                int receiverId = conversation.OtherUserId.Value;

                // Notify receiver even when they are on Chat List
                await Clients.Group(GetUserGroupName(receiverId))
                    .SendAsync("ReceiveMessage", message);
            }
            else
            {
                // Fallback for group conversations
                await Clients.Group(GetGroupName(conversationId))
                    .SendAsync("ReceiveMessage", message);
            }

            // Send background notifications to every other participant/device.
            // Push is intentionally independent of SignalR presence: a second device
            // should still receive a notification when one device is actively connected.
            var recipientIds = await _db.ConversationParticipants
                .AsNoTracking()
                .Where(x => x.ConversationId == conversationId && x.UserId != senderId)
                .Select(x => x.UserId)
                .Distinct()
                .ToListAsync();

            string pushBody = string.IsNullOrWhiteSpace(message.Content)
                ? "You received a new message."
                : message.Content.Length > 140 ? message.Content[..140] : message.Content;

            foreach (var recipientId in recipientIds)
                await _pushNotifications.SendToUserAsync(
                    recipientId, "New message from " + message.SenderName,
                    pushBody, conversationId);

        }

        // Notify other participants that current user is typing
        public async Task UserTyping(int conversationId)
        {
            int userId = GetCurrentUserId();

            if (conversationId <= 0)
                throw new HubException("Invalid conversation.");

            bool isParticipant =
                await _chatService.IsParticipantAsync(
                    conversationId, userId);

            if (!isParticipant)
                throw new HubException("Access denied.");

            await Clients.GroupExcept(
                GetGroupName(conversationId),
                Context.ConnectionId
            ).SendAsync("UserTyping", userId);
        }

        // Notify other participants that current user stopped typing
        public async Task UserStoppedTyping(int conversationId)
        {
            int userId = GetCurrentUserId();

            if (conversationId <= 0)
                throw new HubException("Invalid conversation.");

            bool isParticipant =
                await _chatService.IsParticipantAsync(
                    conversationId, userId);

            if (!isParticipant)
                throw new HubException("Access denied.");

            await Clients.GroupExcept(
                GetGroupName(conversationId),
                Context.ConnectionId
            ).SendAsync("UserStoppedTyping", userId);
        }

        // Mark messages as Delivered
        public async Task MarkMessagesAsDelivered(int conversationId)
        {
            int receiverId = GetCurrentUserId();

            if (conversationId <= 0)
                throw new HubException("Invalid conversation.");

            bool isParticipant =
                await _chatService.IsParticipantAsync(
                    conversationId, receiverId);

            if (!isParticipant)
                throw new HubException("Access denied.");

            await _chatService.MarkMessagesAsDeliveredAsync(
                conversationId, receiverId);

            await Clients.Group(GetGroupName(conversationId))
                .SendAsync("MessagesDelivered", receiverId, conversationId);
        }

        // Mark messages as Seen
        public async Task MarkMessagesAsRead(int conversationId)
        {
            int readerId = GetCurrentUserId();

            if (conversationId <= 0)
                throw new HubException("Invalid conversation.");

            bool isParticipant =
                await _chatService.IsParticipantAsync(
                    conversationId, readerId);

            if (!isParticipant)
                throw new HubException("Access denied.");

            await _chatService.MarkMessagesAsReadAsync(
                conversationId, readerId);

            await Clients.Group(GetGroupName(conversationId))
                .SendAsync("MessagesRead", readerId, conversationId);
        }

        // Get logged-in user's ID
        private int GetCurrentUserId()
        {
            string? userId = Context.User?
                .FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (!int.TryParse(userId, out int id))
                throw new HubException("User authentication failed.");

            return id;
        }

        // Conversation group
        private static string GetGroupName(int conversationId)
        {
            return $"conversation_{conversationId}";
        }

        // Personal user group
        private static string GetUserGroupName(int userId)
        {
            return $"user_{userId}";
        }
    }
}
