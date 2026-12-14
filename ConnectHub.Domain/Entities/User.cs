using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ConnectHub.Domain.Entities
{
    public class User
    {
        public int Id { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string PasswordHash { get; set; } = string.Empty;
        public string? ProfileImageUrl { get; set; }
        public bool IsOnline { get; set; } = false;
        public DateTime? LastSeenAt { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? UpdatedAt { get; set; }
        public ICollection<ConversationParticipant> ConversationParticipants { get; set; } = new List<ConversationParticipant>();
        public ICollection<Message> SentMessages { get; set; } = new List<Message>();
    }
    public class Conversation
    {
        public int Id { get; set; }
        public bool IsGroup { get; set; } = false;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public ICollection<ConversationParticipant> Participants { get; set; } = new List<ConversationParticipant>();
        public ICollection<Message> Messages { get; set; } = new List<Message>();
    }
    public class ConversationParticipant
    {
        public int Id { get; set; }
        public int ConversationId { get; set; }
        public int UserId { get; set; }
        public DateTime JoinedAt { get; set; } = DateTime.UtcNow;

        // Per-user soft delete / clear point. Other participants keep their history.
        // Messages sent after this timestamp make the chat visible again for this user.
        public DateTime? DeletedAt { get; set; }
        public bool IsHidden { get; set; } = false;

        public Conversation Conversation { get; set; } = null!;
        public User User { get; set; } = null!;
    }
    public class Message
    {
        public int Id { get; set; }
        public int ConversationId { get; set; }
        public int SenderId { get; set; }
        public string Content { get; set; } = string.Empty;
        public DateTime SentAt { get; set; } = DateTime.UtcNow;
        public DateTime? DeliveredAt { get; set; }
        public DateTime? ReadAt { get; set; }
        public Conversation Conversation { get; set; } = null!;
        public User Sender { get; set; } = null!;
        public ICollection<MessageAttachment> Attachments { get; set; } = new List<MessageAttachment>();
        public bool IsDeletedForEveryone { get; set; } = false;
        public DateTime? DeletedForEveryoneAt { get; set; }
        public ICollection<MessageDeletion> UserDeletions { get; set; } = new List<MessageDeletion>();
        public int? ReplyToMessageId { get; set; }
        public Message? ReplyToMessage { get; set; }
        public int? ForwardedFromMessageId { get; set; }
        public Message? ForwardedFromMessage { get; set; }
        public DateTime? EditedAt { get; set; }
        public ICollection<MessageReaction> Reactions { get; set; } = new List<MessageReaction>();
        public ICollection<StarredMessage> StarredByUsers { get; set; } = new List<StarredMessage>();
    }
    public class MessageReaction
    {
        public int Id { get; set; }
        public int MessageId { get; set; }
        public int UserId { get; set; }
        public string Emoji { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public Message Message { get; set; } = null!;
        public User User { get; set; } = null!;
    }
    public class StarredMessage
    {
        public int Id { get; set; }
        public int MessageId { get; set; }
        public int UserId { get; set; }
        public DateTime StarredAt { get; set; } = DateTime.UtcNow;
        public Message Message { get; set; } = null!;
        public User User { get; set; } = null!;
    }
    public class MessageDeletion
    {
        public int Id { get; set; }
        public int MessageId { get; set; }
        public int UserId { get; set; }
        public DateTime DeletedAt { get; set; } = DateTime.UtcNow;
        public Message Message { get; set; } = null!;
        public User User { get; set; } = null!;
    }
    public class CallLog
    {
        public int Id { get; set; }
        public int ConversationId { get; set; }
        public int CallerId { get; set; }
        public int ReceiverId { get; set; }
        public bool IsVideo { get; set; }
        // Ringing, Accepted, Rejected, Missed, Completed
        public string Status { get; set; } = "Ringing";
        public DateTime StartedAt { get; set; } = DateTime.UtcNow;
        public DateTime? AcceptedAt { get; set; }
        public DateTime? EndedAt { get; set; }
    }
}
