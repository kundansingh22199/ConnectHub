
using ConnectHub.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace ConnectHub.Web.Controllers
{
    [Authorize]
    public class ChatController : Controller
    {
        private readonly IChatService _chatService;

        public ChatController(IChatService chatService)
        {
            _chatService = chatService;
        }

        // Chat main page
        public async Task<IActionResult> Index()
        {
            int userId = GetCurrentUserId();

            var conversations =
                await _chatService.GetConversationsAsync(userId);

            return View(conversations);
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

            return RedirectToAction(nameof(Conversation), new
            {
                id = conversationId
            });
        }
        // Load messages of selected conversation

        // Load messages and selected user's details
        public async Task<IActionResult> Conversation(int id)
        {
            if (id <= 0)
                return BadRequest();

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

            // Conversation details for chat header
            ViewBag.ConversationId = id;
            ViewBag.ChatUserName = currentConversation.DisplayName;
            ViewBag.ChatUserId = currentConversation.OtherUserId;
            ViewBag.ChatUserIsOnline = currentConversation.IsOnline;
            ViewBag.ChatUserLastSeen = currentConversation.LastSeenAt;

            return View("Conversation", messages);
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
