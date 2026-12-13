
using ConnectHub.Application.DTOs;
using ConnectHub.Application.Interfaces;
using ConnectHub.Domain.Entities;
using ConnectHub.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace ConnectHub.Infrastructure.Services
{
    public class ChatService : IChatService
    {
        private readonly ApplicationDbContext _context;

        public ChatService(ApplicationDbContext context)
        {
            _context = context;
        }

        // Get all conversations of logged-in user
        public async Task<List<ConversationResponse>> GetConversationsAsync(
            int userId)
        {
            var conversations = await _context.ConversationParticipants
                .Where(x => x.UserId == userId &&
                    (!x.IsHidden || (x.DeletedAt != null && x.Conversation.Messages.Any(m => m.SentAt > x.DeletedAt.Value && !m.IsDeletedForEveryone && !m.UserDeletions.Any(d => d.UserId == userId)))))
                .Select(x => new ConversationResponse
                {
                    Id = x.Conversation.Id,
                    IsGroup = x.Conversation.IsGroup,

                    DisplayName = x.Conversation.IsGroup
                        ? "Group Chat"
                        : x.Conversation.Participants
                            .Where(p => p.UserId != userId)
                            .Select(p => p.User.FullName)
                            .FirstOrDefault() ?? "Unknown User",

                    ProfileImageUrl = x.Conversation.IsGroup
                        ? null
                        : x.Conversation.Participants
                            .Where(p => p.UserId != userId)
                            .Select(p => p.User.ProfileImageUrl)
                            .FirstOrDefault(),

                    IsOnline = !x.Conversation.IsGroup &&
                        x.Conversation.Participants
                            .Where(p => p.UserId != userId)
                            .Select(p => p.User.IsOnline)
                            .FirstOrDefault(),

                    OtherUserId = x.Conversation.IsGroup
                        ? null
                        : x.Conversation.Participants
                            .Where(p => p.UserId != userId)
                            .Select(p => (int?)p.UserId)
                            .FirstOrDefault(),

                    LastMessage = x.Conversation.Messages
                        .Where(m => (x.DeletedAt == null || m.SentAt > x.DeletedAt.Value) && !m.UserDeletions.Any(d => d.UserId == userId))
                        .OrderByDescending(m => m.SentAt)
                        .Select(m => m.IsDeletedForEveryone ? "This message was deleted" : m.Content)
                        .FirstOrDefault(),

                    LastMessageAt = x.Conversation.Messages
                         .Where(m => (x.DeletedAt == null || m.SentAt > x.DeletedAt.Value) && !m.UserDeletions.Any(d => d.UserId == userId))
                        .OrderByDescending(m => m.SentAt)
                        .Select(m => (DateTime?)m.SentAt)
                        .FirstOrDefault(),

                    LastMessageSenderId = x.Conversation.Messages
                        .Where(m => (x.DeletedAt == null || m.SentAt > x.DeletedAt.Value) && !m.UserDeletions.Any(d => d.UserId == userId))
                        .OrderByDescending(m => m.SentAt)
                        .Select(m => (int?)m.SenderId)
                        .FirstOrDefault(),

                    LastMessageDeliveredAt = x.Conversation.Messages
                        .Where(m => (x.DeletedAt == null || m.SentAt > x.DeletedAt.Value) && !m.UserDeletions.Any(d => d.UserId == userId))
                        .OrderByDescending(m => m.SentAt)
                        .Select(m => m.DeliveredAt)
                        .FirstOrDefault(),

                    LastMessageReadAt = x.Conversation.Messages
                        .Where(m => (x.DeletedAt == null || m.SentAt > x.DeletedAt.Value) && !m.UserDeletions.Any(d => d.UserId == userId))
                        .OrderByDescending(m => m.SentAt)
                        .Select(m => m.ReadAt)
                        .FirstOrDefault(),

                    LastMessageAttachmentType = x.Conversation.Messages
                        .Where(m => (x.DeletedAt == null || m.SentAt > x.DeletedAt.Value) && !m.UserDeletions.Any(d => d.UserId == userId))
                        .OrderByDescending(m => m.SentAt)
                         .Select(m => m.IsDeletedForEveryone ? null : m.Attachments.Select(a => a.AttachmentType).FirstOrDefault())
                        .FirstOrDefault(),

                    // Count only incoming messages that have not been read.
                    // Delivered messages remain unread until the conversation is opened.
                    UnreadCount = x.Conversation.Messages
                        .Count(m => m.SenderId != userId && m.ReadAt == null && !m.IsDeletedForEveryone &&
                            (x.DeletedAt == null || m.SentAt > x.DeletedAt.Value) &&
                            !m.UserDeletions.Any(d => d.UserId == userId)),

                    LastSeenAt = x.Conversation.IsGroup
                        ? null
                        : x.Conversation.Participants
                            .Where(p => p.UserId != userId)
                            .Select(p => p.User.LastSeenAt)
                            .FirstOrDefault()
                })
                .ToListAsync();

            return conversations
                .OrderByDescending(x => x.LastMessageAt)
                .ToList();
        }

        // Hide/clear a conversation only for the current participant.
        public async Task<bool> DeleteChatAsync(int conversationId, int userId)
        {
            var participant = await _context.ConversationParticipants
                .FirstOrDefaultAsync(x =>
                    x.ConversationId == conversationId &&
                    x.UserId == userId);

            if (participant == null)
                return false;

            participant.DeletedAt = DateTime.UtcNow;
            participant.IsHidden = true;

            await _context.SaveChangesAsync();
            return true;
        }

        // Delete one message for the current user or for every participant.
        public async Task<bool> DeleteMessageAsync(int messageId, int userId, bool forEveryone)
        {
            var message = await _context.Messages
                .Include(x => x.UserDeletions)
                .FirstOrDefaultAsync(x => x.Id == messageId);

            if (message == null || !await IsParticipantAsync(message.ConversationId, userId))
                return false;

            if (forEveryone)
            {
                if (message.SenderId != userId)
                    return false;

                message.IsDeletedForEveryone = true;
                message.DeletedForEveryoneAt = DateTime.UtcNow;
            }
            else if (!message.UserDeletions.Any(x => x.UserId == userId))
            {
                _context.MessageDeletions.Add(new MessageDeletion
                {
                    MessageId = message.Id,
                    UserId = userId,
                    DeletedAt = DateTime.UtcNow
                });
            }

            await _context.SaveChangesAsync();
            return true;
        }

        // Get messages of a particular conversation
        public async Task<List<MessageResponse>> GetMessagesAsync(
            int conversationId,
            int userId)
        {
            bool isParticipant = await IsParticipantAsync(conversationId, userId);
            if (!isParticipant)
                return new List<MessageResponse>();

            var messages = await _context.Messages
                .Where(x => x.ConversationId == conversationId &&
                    !x.UserDeletions.Any(d => d.UserId == userId) &&
                    (x.SentAt > (_context.ConversationParticipants
                        .Where(p => p.ConversationId == conversationId && p.UserId == userId)
                        .Select(p => p.DeletedAt)
                        .FirstOrDefault() ?? DateTime.MinValue)))
                .OrderBy(x => x.SentAt)
                .Select(x => new MessageResponse
                {
                    Id = x.Id,
                    ConversationId = x.ConversationId,
                    SenderId = x.SenderId,
                    SenderName = x.Sender.FullName,
                    SenderImageUrl = x.Sender.ProfileImageUrl,
                    Content = x.IsDeletedForEveryone ? "This message was deleted" : x.Content,
                    IsDeletedForEveryone = x.IsDeletedForEveryone,
                    SentAt = x.SentAt,
                    Attachments = x.IsDeletedForEveryone ? new List<AttachmentResponse>() : x.Attachments.Select(a => new AttachmentResponse
                    {
                        Id = a.Id,
                        OriginalFileName = a.OriginalFileName,
                        ContentType = a.ContentType,
                        AttachmentType = a.AttachmentType,
                        FileSizeBytes = a.FileSizeBytes,
                        Url = "/Chat/DownloadAttachment/" + a.Id
                    }).ToList(),
                    DeliveredAt = x.DeliveredAt,
                    ReadAt = x.ReadAt,
                    ReplyToMessageId = x.ReplyToMessageId,
                    ReplyToContent = x.ReplyToMessage == null
                        ? null
                        : (x.ReplyToMessage.IsDeletedForEveryone
                            ? "This message was deleted"
                            : x.ReplyToMessage.Content),
                    ForwardedFromMessageId = x.ForwardedFromMessageId,
                    ForwardedFromSenderName = x.ForwardedFromMessage == null
                        ? null
                        : x.ForwardedFromMessage.Sender.FullName,
                    IsEdited = x.EditedAt.HasValue
                })
                .ToListAsync();

            if (messages.Count == 0)
                return messages;

            var messageIds = messages.Select(x => x.Id).ToList();

            var reactionRows = await _context.MessageReactions
                .AsNoTracking()
                .Where(x => messageIds.Contains(x.MessageId))
                .Select(x => new { x.MessageId, x.UserId, x.Emoji })
                .ToListAsync();

            var reactionsByMessage = reactionRows
                .GroupBy(x => x.MessageId)
                .ToDictionary(
                    group => group.Key,
                    group => group.GroupBy(x => x.Emoji)
                        .Select(emojiGroup => new MessageReactionResponse
                        {
                            Emoji = emojiGroup.Key,
                            Count = emojiGroup.Count(),
                            ReactedByCurrentUser = emojiGroup.Any(x => x.UserId == userId)
                        })
                        .ToList());

            var starredMessageIds = await _context.StarredMessages
                .AsNoTracking()
                .Where(x => x.UserId == userId && messageIds.Contains(x.MessageId))
                .Select(x => x.MessageId)
                .ToListAsync();

            foreach (var message in messages)
            {
                if (reactionsByMessage.TryGetValue(message.Id, out var reactions))
                    message.Reactions = reactions;

                message.IsStarred = starredMessageIds.Contains(message.Id);
            }

            return messages;
        }

        // Send a new message
        public async Task<MessageResponse?> SendMessageAsync(
            int conversationId,
            int senderId,
            string content)
        {
            if (string.IsNullOrWhiteSpace(content))
                return null;

            content = content.Trim();

            if (content.Length > 5000)
                return null;

            bool isParticipant = await IsParticipantAsync(
                conversationId, senderId);

            if (!isParticipant)
                return null;

            var message = new Message
            {
                ConversationId = conversationId,
                SenderId = senderId,
                Content = content,
                SentAt = DateTime.UtcNow
            };

            _context.Messages.Add(message);

            await _context.SaveChangesAsync();

            var sender = await _context.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == senderId);

            if (sender == null)
                return null;

            return new MessageResponse
            {
                Id = message.Id,
                ConversationId = message.ConversationId,
                SenderId = message.SenderId,
                SenderName = sender.FullName,
                SenderImageUrl = sender.ProfileImageUrl,
                Content = message.Content,
                SentAt = message.SentAt,

                // Read receipt timestamps
                DeliveredAt = message.DeliveredAt,
                ReadAt = message.ReadAt
            };
        }

        public async Task<bool> EditMessageAsync(int messageId, int userId, string content)
        {
            content = content?.Trim() ?? string.Empty;
            if (content.Length == 0 || content.Length > 5000) return false;

            var message = await _context.Messages
                .Include(x => x.Attachments)
                .FirstOrDefaultAsync(x => x.Id == messageId);
            if (message == null || message.SenderId != userId ||
                message.IsDeletedForEveryone || message.Attachments.Any() ||
                !await IsParticipantAsync(message.ConversationId, userId) ||
                message.SentAt < DateTime.UtcNow.AddMinutes(-15))
                return false;

            message.Content = content;
            message.EditedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<MessageResponse?> ForwardMessageAsync(int messageId, int targetConversationId, int userId)
        {
            if (!await IsParticipantAsync(targetConversationId, userId)) return null;

            var source = await _context.Messages
                .Include(x => x.Attachments)
                .FirstOrDefaultAsync(x => x.Id == messageId);
            if (source == null || source.IsDeletedForEveryone ||
                !await IsParticipantAsync(source.ConversationId, userId) ||
                await _context.MessageDeletions.AnyAsync(x => x.MessageId == messageId && x.UserId == userId))
                return null;

            var forwarded = new Message
            {
                ConversationId = targetConversationId,
                SenderId = userId,
                Content = source.Content,
                SentAt = DateTime.UtcNow,
                ForwardedFromMessageId = source.Id,
                Attachments = source.Attachments.Select(a => new MessageAttachment
                {
                    OriginalFileName = a.OriginalFileName,
                    StoredFileName = a.StoredFileName,
                    ContentType = a.ContentType,
                    AttachmentType = a.AttachmentType,
                    FileSizeBytes = a.FileSizeBytes,
                    StoragePath = a.StoragePath,
                    UploadedAt = DateTime.UtcNow
                }).ToList()
            };

            _context.Messages.Add(forwarded);
            await _context.SaveChangesAsync();

            var sender = await _context.Users.AsNoTracking().FirstAsync(x => x.Id == userId);
            // Preserve the first/original sender when a previously forwarded message is forwarded again.
            int originalMessageId = source.ForwardedFromMessageId ?? source.Id;
            int originalSenderId = source.ForwardedFromMessageId.HasValue
                ? await _context.Messages
                    .Where(x => x.Id == source.ForwardedFromMessageId.Value)
                    .Select(x => x.SenderId)
                    .FirstOrDefaultAsync()
                : source.SenderId;

            return new MessageResponse
            {
                Id = forwarded.Id,
                ConversationId = forwarded.ConversationId,
                SenderId = userId,
                SenderName = sender.FullName,
                SenderImageUrl = sender.ProfileImageUrl,
                Content = forwarded.Content,
                SentAt = forwarded.SentAt,
                ForwardedFromMessageId = originalMessageId,
                ForwardedFromSenderName = originalSenderId == userId
                    ? "You" : await _context.Users.Where(x => x.Id == originalSenderId).Select(x => x.FullName).FirstOrDefaultAsync(),
                Attachments = forwarded.Attachments.Select(a => new AttachmentResponse
                {
                    Id = a.Id,
                    OriginalFileName = a.OriginalFileName,
                    ContentType = a.ContentType,
                    AttachmentType = a.AttachmentType,
                    FileSizeBytes = a.FileSizeBytes,
                    Url = "/Chat/DownloadAttachment/" + a.Id
                }).ToList()
            };
        }

        public async Task<List<MessageReactionResponse>?> ToggleReactionAsync(int messageId, int userId, string emoji)
        {
            var allowed = new[] { "👍", "❤️", "😂", "😮", "😢", "🙏" };
            if (!allowed.Contains(emoji) || !await _context.Messages.AnyAsync(x =>
                x.Id == messageId && !x.IsDeletedForEveryone) ||
                !await _context.Messages.AnyAsync(x => x.Id == messageId &&
                    x.Conversation.Participants.Any(p => p.UserId == userId)))
                return null;

            var existing = await _context.MessageReactions.FirstOrDefaultAsync(x =>
                x.MessageId == messageId && x.UserId == userId && x.Emoji == emoji);
            if (existing == null)
                _context.MessageReactions.Add(new MessageReaction { MessageId = messageId, UserId = userId, Emoji = emoji });
            else
                _context.MessageReactions.Remove(existing);

            await _context.SaveChangesAsync();
            return await _context.MessageReactions
                .Where(x => x.MessageId == messageId)
                .GroupBy(x => x.Emoji)
                .Select(g => new MessageReactionResponse
                {
                    Emoji = g.Key,
                    Count = g.Count(),
                    ReactedByCurrentUser = g.Any(x => x.UserId == userId)
                }).ToListAsync();
        }

        public async Task<bool> ToggleStarredMessageAsync(int messageId, int userId)
        {
            var messageExists = await _context.Messages.AnyAsync(x =>
                x.Id == messageId && !x.IsDeletedForEveryone &&
                x.Conversation.Participants.Any(p => p.UserId == userId));
            if (!messageExists) return false;

            var existing = await _context.StarredMessages.FirstOrDefaultAsync(x =>
                x.MessageId == messageId && x.UserId == userId);
            if (existing == null)
                _context.StarredMessages.Add(new StarredMessage { MessageId = messageId, UserId = userId });
            else
                _context.StarredMessages.Remove(existing);

            await _context.SaveChangesAsync();
            return true;
        }

        // Check conversation membership
        public async Task<bool> IsParticipantAsync(
            int conversationId,
            int userId)
        {
            return await _context.ConversationParticipants
                .AnyAsync(x =>
                    x.ConversationId == conversationId &&
                    x.UserId == userId);
        }

        // Get all users except logged-in user
        public async Task<List<UserResponse>> GetAllUsersAsync(
            int currentUserId)
        {
            var users = await _context.Users
                .AsNoTracking()
                .Where(x => x.Id != currentUserId)
                .OrderBy(x => x.FullName)
                .Select(x => new UserResponse
                {
                    Id = x.Id,
                    FullName = x.FullName,
                    Email = x.Email,
                    ProfileImageUrl = x.ProfileImageUrl,
                    IsOnline = x.IsOnline,
                    LastSeenAt = x.LastSeenAt
                })
                .ToListAsync();

            return users;
        }

        // Start a new one-to-one conversation
        public async Task<int> StartConversationAsync(
            int currentUserId,
            int otherUserId)
        {
            if (currentUserId <= 0 || otherUserId <= 0 ||
                currentUserId == otherUserId)
            {
                return 0;
            }

            bool currentUserExists = await _context.Users
                .AnyAsync(x => x.Id == currentUserId);

            bool otherUserExists = await _context.Users
                .AnyAsync(x => x.Id == otherUserId);

            if (!currentUserExists || !otherUserExists)
                return 0;

            var existingParticipant =
                await _context.ConversationParticipants
                    .Where(x =>
                        x.UserId == currentUserId &&
                        !x.Conversation.IsGroup &&
                        x.Conversation.Participants.Count() == 2 &&
                        x.Conversation.Participants.Any(
                            p => p.UserId == otherUserId))
                    .FirstOrDefaultAsync();

            if (existingParticipant != null)
            {
                // Starting a chat again unhides it, but DeletedAt still hides old history.
                existingParticipant.IsHidden = false;
                await _context.SaveChangesAsync();
                return existingParticipant.ConversationId;
            }

            var conversation = new Conversation
            {
                IsGroup = false,
                CreatedAt = DateTime.UtcNow,

                Participants = new List<ConversationParticipant>
                {
                    new ConversationParticipant
                    {
                        UserId = currentUserId,
                        JoinedAt = DateTime.UtcNow
                    },
                    new ConversationParticipant
                    {
                        UserId = otherUserId,
                        JoinedAt = DateTime.UtcNow
                    }
                }
            };

            _context.Conversations.Add(conversation);

            await _context.SaveChangesAsync();

            return conversation.Id;
        }

        // Update user's online/offline status
        public async Task UpdateUserOnlineStatusAsync(
            int userId,
            bool isOnline)
        {
            var user = await _context.Users
                .FirstOrDefaultAsync(x => x.Id == userId);

            if (user == null)
                return;

            user.IsOnline = isOnline;
            user.UpdatedAt = DateTime.UtcNow;

            if (!isOnline)
            {
                user.LastSeenAt = DateTime.UtcNow;
            }

            await _context.SaveChangesAsync();
        }

        // Update user's last seen time
        public async Task UpdateUserLastSeenAsync(int userId)
        {
            var user = await _context.Users
                .FirstOrDefaultAsync(x => x.Id == userId);

            if (user == null)
                return;

            user.LastSeenAt = DateTime.UtcNow;
            user.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();
        }
        // Mark received messages as Delivered
        public async Task MarkMessagesAsDeliveredAsync(
            int conversationId,
            int receiverId)
        {
            bool isParticipant = await IsParticipantAsync(
                conversationId, receiverId);

            if (!isParticipant)
                return;

            var messages = await _context.Messages
                .Where(x =>
                    x.ConversationId == conversationId &&
                    x.SenderId != receiverId &&
                    x.DeliveredAt == null)
                .ToListAsync();

            foreach (var message in messages)
            {
                message.DeliveredAt = DateTime.UtcNow;
            }

            await _context.SaveChangesAsync();
        }
        // Mark received messages as Seen
        public async Task MarkMessagesAsReadAsync(
            int conversationId,
            int readerId)
        {
            bool isParticipant = await IsParticipantAsync(
                conversationId, readerId);

            if (!isParticipant)
                return;

            var messages = await _context.Messages
                .Where(x =>
                    x.ConversationId == conversationId &&
                    x.SenderId != readerId &&
                    x.ReadAt == null)
                .ToListAsync();

            foreach (var message in messages)
            {
                message.DeliveredAt ??= DateTime.UtcNow;
                message.ReadAt = DateTime.UtcNow;
            }

            await _context.SaveChangesAsync();
        }
    }
}
