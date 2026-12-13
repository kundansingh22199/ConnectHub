using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ConnectHub.Application.DTOs
{
    public class MessageResponse
    {
        public int Id { get; set; }

        public int ConversationId { get; set; }

        public int SenderId { get; set; }

        public string SenderName { get; set; } = string.Empty;

        public string? SenderImageUrl { get; set; }


        public string Content { get; set; } = string.Empty;

        public bool IsDeletedForEveryone { get; set; }

        public DateTime SentAt { get; set; }

        // Message delivery time
        public DateTime? DeliveredAt { get; set; }

        // Message read time
        public DateTime? ReadAt { get; set; }

        public List<AttachmentResponse> Attachments { get; set; } = new();
        public int? ReplyToMessageId { get; set; }
        public string? ReplyToContent { get; set; }
        public int? ForwardedFromMessageId { get; set; }
        public string? ForwardedFromSenderName { get; set; }
        public bool IsEdited { get; set; }
        public List<MessageReactionResponse> Reactions { get; set; } = new();
        public bool IsStarred { get; set; }
    }
}

namespace ConnectHub.Application.DTOs
{
    public class MessageReactionResponse
    {
        public string Emoji { get; set; } = string.Empty;
        public int Count { get; set; }
        public bool ReactedByCurrentUser { get; set; }
    }
}
