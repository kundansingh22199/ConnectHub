
using ConnectHub.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ConnectHub.Infrastructure.Data;
using ConnectHub.Domain.Entities;
using ConnectHub.Web.Hubs;
using Microsoft.AspNetCore.SignalR;
using ConnectHub.Application.DTOs;
using ConnectHub.Web.Services;
using System.IO;
using System.Security.Claims;

namespace ConnectHub.Web.Controllers
{
    [Authorize]
    public class ChatController : Controller
    {
        private readonly IChatService _chatService;
        private readonly ApplicationDbContext _context;
        private readonly IWebHostEnvironment _environment;
        private readonly IHubContext<ChatHub> _chatHub;
        private readonly PushNotificationService _pushNotifications;

        public ChatController(
            IChatService chatService,
            ApplicationDbContext context,
            IWebHostEnvironment environment,
            IHubContext<ChatHub> chatHub,
            PushNotificationService pushNotifications)
        {
            _chatService = chatService;
            _context = context;
            _environment = environment;
            _chatHub = chatHub;
            _pushNotifications = pushNotifications;
        }

        // Chat main page
        public async Task<IActionResult> Index()
        {
            int userId = GetCurrentUserId();

            var conversations =
                await _chatService.GetConversationsAsync(userId);

            return View(conversations);
        }

        // Delete/clear a chat only for the currently signed-in user.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteChat(int conversationId)
        {
            int userId = GetCurrentUserId();

            if (conversationId <= 0)
                return BadRequest(new { success = false, message = "Invalid conversation." });

            bool deleted = await _chatService.DeleteChatAsync(conversationId, userId);
            if (!deleted)
                return NotFound(new { success = false, message = "Conversation not found." });

            int? activeConversationId = HttpContext.Session.GetInt32("ActiveConversationId");
            if (activeConversationId == conversationId)
                HttpContext.Session.Remove("ActiveConversationId");

            return Ok(new { success = true, message = "Chat deleted from your chat list." });
        }

        // Display all registered users
        public async Task<IActionResult> Users()
        {
            int currentUserId = GetCurrentUserId();

            var users = await _chatService.GetAllUsersAsync(currentUserId);

            return View(users);
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> StartConversation(int userId)
        {
            int currentUserId = GetCurrentUserId();

            int conversationId = await _chatService.StartConversationAsync(
                currentUserId, userId);

            if (conversationId <= 0)
            {
                TempData["Error"] = "Unable to start conversation.";
                return RedirectToAction(nameof(Users));
            }

            HttpContext.Session.SetInt32("ActiveConversationId", conversationId);
            return RedirectToAction(nameof(Conversation));
        }
        // Store the selected conversation on the server; its database ID never appears in the URL.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> OpenConversation(int conversationId)
        {
            int userId = GetCurrentUserId();

            if (conversationId <= 0 ||
                !await _chatService.IsParticipantAsync(conversationId, userId))
                return Forbid();

            HttpContext.Session.SetInt32("ActiveConversationId", conversationId);
            return RedirectToAction(nameof(Conversation));
        }

        // Load the conversation selected in the authenticated user's server-side session.
        public async Task<IActionResult> Conversation()
        {
            int? selectedConversationId = HttpContext.Session.GetInt32("ActiveConversationId");
            if (!selectedConversationId.HasValue || selectedConversationId.Value <= 0)
                return RedirectToAction(nameof(Index));

            int id = selectedConversationId.Value;
            int userId = GetCurrentUserId();

            bool isParticipant =
                await _chatService.IsParticipantAsync(id, userId);

            if (!isParticipant)
                return Forbid();

            // Get all conversations of current user
            var conversations =
                await _chatService.GetConversationsAsync(userId);

            // Find the currently opened conversation
            var currentConversation =
                conversations.FirstOrDefault(c => c.Id == id);

            if (currentConversation == null)
                return NotFound();

            // Get messages
            var messages =
                await _chatService.GetMessagesAsync(id, userId);

            // Persisted audio/video call events are shown in this conversation's timeline.
            ViewBag.CallHistory = await _context.CallLogs
                .AsNoTracking()
                .Where(x => x.ConversationId == id)
                .OrderBy(x => x.StartedAt)
                .ToListAsync();

            // Conversation details for chat header
            ViewBag.ConversationId = id;
            ViewBag.ForwardConversations = conversations.Where(c => c.Id != id).ToList();
            ViewBag.ChatUserName = currentConversation.DisplayName;
            ViewBag.ChatUserId = currentConversation.OtherUserId;
            ViewBag.ChatUserIsOnline = currentConversation.IsOnline;
            ViewBag.ChatUserLastSeen = currentConversation.LastSeenAt;

            return View("Conversation", messages);
        }



        // Upload an attachment to a conversation.
        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(26_214_400)]
        public async Task<IActionResult> UploadAttachment(
            int conversationId,
            IFormFile? file,
            string? caption)
        {
            int userId = GetCurrentUserId();

            if (conversationId <= 0 ||
                !await _chatService.IsParticipantAsync(conversationId, userId))
                return Forbid();

            if (file == null || file.Length <= 0)
                return BadRequest(new { message = "Please select a file." });

            const long maxFileSize = 25 * 1024 * 1024;
            if (file.Length > maxFileSize)
                return BadRequest(new { message = "Maximum file size is 25 MB." });

            string extension = Path.GetExtension(file.FileName).ToLowerInvariant();

            var allowedTypes = new Dictionary<string, (string ContentType, string Category)>
            {
                [".jpg"] = ("image/jpeg", "Image"),
                [".jpeg"] = ("image/jpeg", "Image"),
                [".png"] = ("image/png", "Image"),
                [".gif"] = ("image/gif", "Image"),
                [".webp"] = ("image/webp", "Image"),
                [".mp3"] = ("audio/mpeg", "Audio"),
                [".wav"] = ("audio/wav", "Audio"),
                [".ogg"] = ("audio/ogg", "Audio"),
                [".m4a"] = ("audio/mp4", "Audio"),
                [".mp4"] = ("video/mp4", "Video"),
                [".webm"] = ("video/webm", "Video"),
                [".mov"] = ("video/quicktime", "Video"),
                [".pdf"] = ("application/pdf", "Document"),
                [".doc"] = ("application/msword", "Document"),
                [".docx"] = ("application/vnd.openxmlformats-officedocument.wordprocessingml.document", "Document"),
                [".xls"] = ("application/vnd.ms-excel", "Document"),
                [".xlsx"] = ("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Document"),
                [".txt"] = ("text/plain", "Document")
            };

            if (!allowedTypes.TryGetValue(extension, out var fileInfo))
                return BadRequest(new { message = "This file type is not allowed." });

            string? safeCaption = string.IsNullOrWhiteSpace(caption) ? null : caption.Trim();
            if (safeCaption?.Length > 1000)
                return BadRequest(new { message = "Caption cannot exceed 1000 characters." });

            string storageFolder = Path.Combine(
                _environment.ContentRootPath, "App_Data", "ChatUploads");
            Directory.CreateDirectory(storageFolder);

            string storedFileName = $"{Guid.NewGuid():N}{extension}";
            string physicalPath = Path.Combine(storageFolder, storedFileName);
            string relativePath = Path.Combine("App_Data", "ChatUploads", storedFileName)
                .Replace(Path.DirectorySeparatorChar, '/');

            var message = new Message
            {
                ConversationId = conversationId,
                SenderId = userId,
                Content = safeCaption ?? string.Empty,
                SentAt = DateTime.UtcNow
            };

            var attachment = new MessageAttachment
            {
                OriginalFileName = Path.GetFileName(file.FileName),
                StoredFileName = storedFileName,
                ContentType = fileInfo.ContentType,
                AttachmentType = fileInfo.Category,
                FileSizeBytes = file.Length,
                StoragePath = relativePath,
                UploadedAt = DateTime.UtcNow,
                Message = message
            };

            try
            {
                await using (var stream = new FileStream(
                    physicalPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    await file.CopyToAsync(stream);
                }

                _context.Messages.Add(message);
                _context.MessageAttachments.Add(attachment);
                await _context.SaveChangesAsync();
            }
            catch
            {
                if (System.IO.File.Exists(physicalPath))
                    System.IO.File.Delete(physicalPath);
                throw;
            }

            // Build the same message payload used by the text-chat SignalR event.
            var sender = await _context.Users
                .AsNoTracking()
                .FirstAsync(u => u.Id == userId);

            var realtimeMessage = new MessageResponse
            {
                Id = message.Id,
                ConversationId = conversationId,
                SenderId = userId,
                SenderName = sender.FullName,
                SenderImageUrl = sender.ProfileImageUrl,
                Content = message.Content,
                SentAt = message.SentAt,
                Attachments = new List<AttachmentResponse>
                {
                    new AttachmentResponse
                    {
                        Id = attachment.Id,
                        OriginalFileName = attachment.OriginalFileName,
                        ContentType = attachment.ContentType,
                        AttachmentType = attachment.AttachmentType,
                        FileSizeBytes = attachment.FileSizeBytes,
                        Url = Url.Action(
                            nameof(DownloadAttachment),
                            "Chat",
                            new { id = attachment.Id }) ?? string.Empty
                    }
                }
            };

            // Deliver to every participant's personal SignalR group,
            // including users who are currently viewing another page.
            var participantIds = await _context.ConversationParticipants
                .AsNoTracking()
                .Where(p => p.ConversationId == conversationId)
                .Select(p => p.UserId)
                .ToListAsync();

            foreach (int participantId in participantIds)
            {
                await _chatHub.Clients
                    .Group($"user_{participantId}")
                    .SendAsync("ReceiveMessage", realtimeMessage);
            }

            foreach (int recipientId in participantIds.Where(id => id != userId))
            {
                string attachmentLabel = fileInfo.Category == "Image" ? "Photo" :
                    fileInfo.Category == "Video" ? "Video" :
                    fileInfo.Category == "Audio" ? "Audio" : "Document";
                await _pushNotifications.SendToUserAsync(
                    recipientId, "New " + attachmentLabel + " from " + sender.FullName,
                    safeCaption ?? "You received a " + attachmentLabel.ToLowerInvariant() + ".",
                    conversationId);
            }

            // AJAX uploads stay on the conversation page; the SignalR event
            // renders the newly uploaded attachment for sender and receiver.
            if (string.Equals(
                Request.Headers["X-Requested-With"].ToString(),
                "XMLHttpRequest",
                StringComparison.OrdinalIgnoreCase))
            {
                return Ok(new { success = true });
            }

            TempData["Success"] = "File uploaded successfully.";

            HttpContext.Session.SetInt32("ActiveConversationId", conversationId);
            return RedirectToAction(nameof(Conversation));
        }

        // Delete a message for the current user or for every participant.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteMessage(int messageId, bool forEveryone = false)
        {
            int userId = GetCurrentUserId();
            var message = await _context.Messages
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == messageId);

            if (message == null)
                return NotFound(new { success = false, message = "Message not found." });

            if (!await _chatService.IsParticipantAsync(message.ConversationId, userId))
                return Forbid();

            if (forEveryone && message.SenderId != userId)
                return Forbid();

            bool deleted = await _chatService.DeleteMessageAsync(messageId, userId, forEveryone);
            if (!deleted)
                return BadRequest(new { success = false, message = "Message could not be deleted." });

            var participantIds = await _context.ConversationParticipants
                .AsNoTracking()
                .Where(p => p.ConversationId == message.ConversationId)
                .Select(p => p.UserId)
                .ToListAsync();

            var recipients = forEveryone ? participantIds : new List<int> { userId };
            foreach (int participantId in recipients)
            {
                await _chatHub.Clients.Group($"user_{participantId}")
                    .SendAsync("MessageDeleted", messageId, forEveryone, userId, message.ConversationId);
            }

            return Ok(new { success = true, forEveryone, message = forEveryone ? "Message deleted for everyone." : "Message deleted for you." });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditMessage(int messageId, string content)
        {
            int userId = GetCurrentUserId();
            var message = await _context.Messages.AsNoTracking().FirstOrDefaultAsync(x => x.Id == messageId);
            if (message == null) return NotFound(new { success = false, message = "Message not found." });
            if (!await _chatService.IsParticipantAsync(message.ConversationId, userId)) return Forbid();
            if (message.SenderId != userId) return Forbid();

            bool edited = await _chatService.EditMessageAsync(messageId, userId, content);
            if (!edited) return BadRequest(new { success = false, message = "Message cannot be edited. Only your text messages from the last 15 minutes can be edited." });

            await _chatHub.Clients.Group($"user_{userId}")
                .SendAsync("MessageEdited", messageId, content.Trim(), DateTime.UtcNow);
            var participants = await _context.ConversationParticipants
                .Where(x => x.ConversationId == message.ConversationId && x.UserId != userId)
                .Select(x => x.UserId).ToListAsync();
            foreach (var participantId in participants)
                await _chatHub.Clients.Group($"user_{participantId}")
                    .SendAsync("MessageEdited", messageId, content.Trim(), DateTime.UtcNow);

            return Ok(new { success = true, message = "Message updated." });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ForwardMessage(int messageId, int targetConversationId)
        {
            int userId = GetCurrentUserId();
            var forwarded = await _chatService.ForwardMessageAsync(messageId, targetConversationId, userId);
            if (forwarded == null) return BadRequest(new { success = false, message = "Message could not be forwarded." });

            var participantIds = await _context.ConversationParticipants
                .Where(x => x.ConversationId == targetConversationId)
                .Select(x => x.UserId).ToListAsync();
            foreach (var participantId in participantIds)
            {
                await _chatHub.Clients.Group($"user_{participantId}").SendAsync("ReceiveMessage", forwarded);
                if (participantId != userId)
                {
                    string preview = string.IsNullOrWhiteSpace(forwarded.Content)
                        ? "You received a forwarded attachment."
                        : forwarded.Content.Length > 140 ? forwarded.Content[..140] : forwarded.Content;
                    await _pushNotifications.SendToUserAsync(
                        participantId, "Forwarded message from " + forwarded.SenderName,
                        preview, targetConversationId);
                }
            }

            return Ok(new { success = true, message = "Message forwarded." });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleReaction(int messageId, string emoji)
        {
            int userId = GetCurrentUserId();
            var reactions = await _chatService.ToggleReactionAsync(messageId, userId, emoji);
            if (reactions == null) return BadRequest(new { success = false, message = "Reaction could not be added." });

            var message = await _context.Messages.AsNoTracking().FirstAsync(x => x.Id == messageId);
            var participantIds = await _context.ConversationParticipants
                .Where(x => x.ConversationId == message.ConversationId)
                .Select(x => x.UserId).ToListAsync();
            foreach (var participantId in participantIds)
                await _chatHub.Clients.Group($"user_{participantId}")
                    .SendAsync("MessageReactionsUpdated", messageId, reactions);

            return Ok(new { success = true, reactions });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleStarredMessage(int messageId)
        {
            int userId = GetCurrentUserId();
            bool changed = await _chatService.ToggleStarredMessageAsync(messageId, userId);
            if (!changed) return BadRequest(new { success = false, message = "Message could not be starred." });
            bool isStarred = await _context.StarredMessages.AnyAsync(x => x.MessageId == messageId && x.UserId == userId);
            return Ok(new { success = true, isStarred });
        }

        // Download only when the current user belongs to the attachment's conversation.
        [HttpGet]
        public async Task<IActionResult> DownloadAttachment(int id)
        {
            int userId = GetCurrentUserId();

            var attachment = await _context.MessageAttachments
                .AsNoTracking()
                .Include(a => a.Message)
                .FirstOrDefaultAsync(a => a.Id == id);

            if (attachment == null)
                return NotFound();

            if (!await _chatService.IsParticipantAsync(
                attachment.Message.ConversationId, userId))
                return Forbid();

            // A deleted message or a message hidden by this user must not expose its attachment URL.
            if (attachment.Message.IsDeletedForEveryone ||
                await _context.MessageDeletions.AnyAsync(d =>
                    d.MessageId == attachment.MessageId && d.UserId == userId))
                return NotFound();

            var participantDeletionAt = await _context.ConversationParticipants
                .Where(p => p.ConversationId == attachment.Message.ConversationId && p.UserId == userId)
                .Select(p => p.DeletedAt)
                .FirstOrDefaultAsync();

            if (participantDeletionAt.HasValue &&
                attachment.Message.SentAt <= participantDeletionAt.Value)
                return NotFound();

            string storageRoot = Path.GetFullPath(Path.Combine(
                _environment.ContentRootPath, "App_Data", "ChatUploads"));
            string physicalPath = Path.GetFullPath(Path.Combine(
                _environment.ContentRootPath,
                attachment.StoragePath.Replace('/', Path.DirectorySeparatorChar)));

            if (!physicalPath.StartsWith(
                storageRoot + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase))
                return BadRequest();

            if (!System.IO.File.Exists(physicalPath))
                return NotFound();

            return PhysicalFile(
                physicalPath,
                attachment.ContentType,
                attachment.OriginalFileName,
                enableRangeProcessing: true);
        }

        // Get logged-in user's ID from authentication cookie
        private int GetCurrentUserId()
        {
            string? userId = User.FindFirstValue(
                ClaimTypes.NameIdentifier);

            if (!int.TryParse(userId, out int id))
                throw new UnauthorizedAccessException();

            return id;
        }
    }
}
