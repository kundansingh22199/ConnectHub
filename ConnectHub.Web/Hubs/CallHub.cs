using ConnectHub.Application.Interfaces;
using ConnectHub.Domain.Entities;
using ConnectHub.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace ConnectHub.Web.Hubs
{
    [Authorize]
    public class CallHub : Hub
    {
        private readonly IChatService _chatService;
        private readonly ApplicationDbContext _db;

        public CallHub(IChatService chatService, ApplicationDbContext db)
        {
            _chatService = chatService;
            _db = db;
        }

        public async Task CallUser(int conversationId, int receiverId, bool isVideo)
        {
            int callerId = GetCurrentUserId();
            await ValidateParticipants(conversationId, callerId, receiverId);

            // Close abandoned ringing attempts from this same pair before starting a new call.
            var staleCalls = await _db.CallLogs
                .Where(x => x.ConversationId == conversationId &&
                    x.CallerId == callerId && x.ReceiverId == receiverId &&
                    x.Status == "Ringing" && x.StartedAt < DateTime.UtcNow.AddMinutes(-1))
                .ToListAsync();
            foreach (var stale in staleCalls)
            {
                stale.Status = "Missed";
                stale.EndedAt = DateTime.UtcNow;
            }

            var call = new CallLog
            {
                ConversationId = conversationId,
                CallerId = callerId,
                ReceiverId = receiverId,
                IsVideo = isVideo,
                Status = "Ringing",
                StartedAt = DateTime.UtcNow
            };
            _db.CallLogs.Add(call);
            await _db.SaveChangesAsync();

            await Clients.User(receiverId.ToString()).SendAsync("IncomingCall", new
            {
                conversationId, callerId, receiverId, isVideo
            });
            await BroadcastCallHistoryAsync(call);
        }

        public async Task AcceptCall(int conversationId, int callerId)
        {
            int receiverId = GetCurrentUserId();
            await ValidateParticipants(conversationId, callerId, receiverId);

            var call = await FindLatestCallAsync(conversationId, callerId, receiverId);
            if (call == null || call.Status != "Ringing")
                throw new HubException("This call is no longer available.");

            call.Status = "Accepted";
            call.AcceptedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();

            await Clients.User(callerId.ToString()).SendAsync("CallAccepted", new
            {
                conversationId, callerId, receiverId
            });
            await Clients.User(receiverId.ToString()).SendAsync("CallAcceptedByReceiver", new
            {
                conversationId, callerId, receiverId
            });
            await BroadcastCallHistoryAsync(call);
        }

        public async Task RejectCall(int conversationId, int callerId)
        {
            int receiverId = GetCurrentUserId();
            await ValidateParticipants(conversationId, callerId, receiverId);

            var call = await FindLatestCallAsync(conversationId, callerId, receiverId);
            if (call != null && call.Status == "Ringing")
            {
                call.Status = "Rejected";
                call.EndedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync();
                await BroadcastCallHistoryAsync(call);
            }

            await Clients.User(callerId.ToString()).SendAsync("CallRejected", new
            {
                conversationId, callerId, receiverId
            });
        }

        public async Task SendOffer(int conversationId, int receiverId, object offer)
        {
            int callerId = GetCurrentUserId();
            await ValidateParticipants(conversationId, callerId, receiverId);
            await Clients.User(receiverId.ToString()).SendAsync("ReceiveOffer", new
            {
                conversationId, callerId, offer
            });
        }

        public async Task SendAnswer(int conversationId, int receiverId, object answer)
        {
            int callerId = GetCurrentUserId();
            await ValidateParticipants(conversationId, callerId, receiverId);
            await Clients.User(receiverId.ToString()).SendAsync("ReceiveAnswer", new
            {
                conversationId, callerId, answer
            });
        }

        public async Task SendIceCandidate(int conversationId, int receiverId, object candidate)
        {
            int callerId = GetCurrentUserId();
            await ValidateParticipants(conversationId, callerId, receiverId);
            await Clients.User(receiverId.ToString()).SendAsync("ReceiveIceCandidate", new
            {
                conversationId, callerId, candidate
            });
        }

        public async Task EndCall(int conversationId, int receiverId)
        {
            int callerId = GetCurrentUserId();
            await ValidateParticipants(conversationId, callerId, receiverId);

            var call = await _db.CallLogs
                .Where(x => x.ConversationId == conversationId &&
                    ((x.CallerId == callerId && x.ReceiverId == receiverId) ||
                     (x.CallerId == receiverId && x.ReceiverId == callerId)))
                .OrderByDescending(x => x.StartedAt)
                .FirstOrDefaultAsync();
            if (call != null && (call.Status == "Ringing" || call.Status == "Accepted"))
            {
                // An unanswered outgoing call is shown as "No answer" to caller
                // and "Missed call" to receiver. Accepted calls become completed.
                call.Status = call.Status == "Accepted" ? "Completed" : "Missed";
                call.EndedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync();
                await BroadcastCallHistoryAsync(call);
            }

            await Clients.Users(new[] { callerId.ToString(), receiverId.ToString() })
                .SendAsync("CallEnded", new { conversationId, callerId, receiverId });
        }

        private async Task<CallLog?> FindLatestCallAsync(int conversationId, int callerId, int receiverId)
        {
            return await _db.CallLogs
                .Where(x => x.ConversationId == conversationId &&
                    x.CallerId == callerId && x.ReceiverId == receiverId)
                .OrderByDescending(x => x.StartedAt)
                .FirstOrDefaultAsync();
        }

        private async Task BroadcastCallHistoryAsync(CallLog call)
        {
            var payload = new
            {
                id = call.Id,
                conversationId = call.ConversationId,
                callerId = call.CallerId,
                receiverId = call.ReceiverId,
                isVideo = call.IsVideo,
                status = call.Status,
                startedAt = call.StartedAt,
                acceptedAt = call.AcceptedAt,
                endedAt = call.EndedAt
            };

            await Clients.Users(new[] { call.CallerId.ToString(), call.ReceiverId.ToString() })
                .SendAsync("CallHistoryUpdated", payload);
        }

        private async Task ValidateParticipants(int conversationId, int user1Id, int user2Id)
        {
            if (user1Id == user2Id)
                throw new HubException("You cannot call yourself.");

            bool user1IsParticipant = await _chatService.IsParticipantAsync(conversationId, user1Id);
            bool user2IsParticipant = await _chatService.IsParticipantAsync(conversationId, user2Id);
            if (!user1IsParticipant || !user2IsParticipant)
                throw new HubException("You are not authorized for this conversation.");
        }

        private int GetCurrentUserId()
        {
            string? userId = Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!int.TryParse(userId, out int id))
                throw new HubException("User not authenticated.");
            return id;
        }
    }
}