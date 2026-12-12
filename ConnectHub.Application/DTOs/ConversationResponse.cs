using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ConnectHub.Application.DTOs
{
    public class ConversationResponse
    {
        public int Id { get; set; }

        public bool IsGroup { get; set; }

        public string DisplayName { get; set; } = string.Empty;

        public string? ProfileImageUrl { get; set; }

        public string? LastMessage { get; set; }

        public DateTime? LastMessageAt { get; set; }
        public int? LastMessageSenderId { get; set; }
        public DateTime? LastMessageDeliveredAt { get; set; }
        public DateTime? LastMessageReadAt { get; set; }
        public string? LastMessageAttachmentType { get; set; }

        // Number of incoming messages that the current user has not read yet.
        public int UnreadCount { get; set; }

        public bool IsOnline { get; set; }

        public int? OtherUserId { get; set; }

        public DateTime? LastSeenAt { get; set; }
    }
}
