using ConnectHub.Application.DTOs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ConnectHub.Application.Interfaces
{
    public interface IChatService
    {
        // Get all conversations of logged-in user
        Task<List<ConversationResponse>> GetConversationsAsync(int userId);

        // Hide/clear a conversation only for the current participant.
        Task<bool> DeleteChatAsync(int conversationId, int userId);

        Task<bool> DeleteMessageAsync(int messageId, int userId, bool forEveryone);
        Task<bool> EditMessageAsync(int messageId, int userId, string content);
        Task<MessageResponse?> ForwardMessageAsync(int messageId, int targetConversationId, int userId);
        Task<List<MessageReactionResponse>?> ToggleReactionAsync(int messageId, int userId, string emoji);
        Task<bool> ToggleStarredMessageAsync(int messageId, int userId);

        // Get messages of a particular conversation
        Task<List<MessageResponse>> GetMessagesAsync(
            int conversationId,
            int userId);

        // Send a new message
        Task<MessageResponse?> SendMessageAsync(
            int conversationId,
            int senderId,
            string content);

        // Check whether user belongs to conversation
        Task<bool> IsParticipantAsync(
            int conversationId,
            int userId);

        Task<List<UserResponse>> GetAllUsersAsync(int currentUserId);
        Task<int> StartConversationAsync(int currentUserId, int otherUserId);
        Task UpdateUserOnlineStatusAsync(int userId, bool isOnline);

        Task UpdateUserLastSeenAsync(int userId);
        // Update message delivery status
        Task MarkMessagesAsDeliveredAsync(
            int conversationId,
            int receiverId);

        // Update message read status
        Task MarkMessagesAsReadAsync(
            int conversationId,
            int readerId);
    }
}
