
using ConnectHub.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using System.Security.Claims;

namespace ConnectHub.Web.Hubs
{
    [Authorize]
    public class CallHub : Hub
    {
        private readonly IChatService _chatService;

        public CallHub(IChatService chatService)
        {
            _chatService = chatService;
        }

        // Call start karna
        public async Task CallUser(
            int conversationId,
            int receiverId,
            bool isVideo)
        {
            int callerId = GetCurrentUserId();

            await ValidateParticipants(conversationId, callerId, receiverId);

            await Clients.User(receiverId.ToString()).SendAsync(
                "IncomingCall",
                new
                {
                    conversationId,
                    callerId,
                    receiverId,
                    isVideo
                });
        }

        // Receiver call accept karega
        public async Task AcceptCall(
            int conversationId,
            int callerId)
        {
            int receiverId = GetCurrentUserId();

            await ValidateParticipants(conversationId, callerId, receiverId);

            await Clients.User(callerId.ToString()).SendAsync(
                "CallAccepted",
                new
                {
                    conversationId,
                    callerId,
                    receiverId
                });

            // Notify the accepting device too, so its incoming ringtone stops
            // immediately even when the user accepted from another page.
            await Clients.User(receiverId.ToString()).SendAsync(
                "CallAcceptedByReceiver",
                new
                {
                    conversationId,
                    callerId,
                    receiverId
                });
        }

        // Receiver call reject karega
        public async Task RejectCall(
            int conversationId,
            int callerId)
        {
            int receiverId = GetCurrentUserId();

            await ValidateParticipants(conversationId, callerId, receiverId);

            await Clients.User(callerId.ToString()).SendAsync(
                "CallRejected",
                new
                {
                    conversationId,
                    callerId,
                    receiverId
                });
        }

        // WebRTC Offer bhejna
        public async Task SendOffer(
            int conversationId,
            int receiverId,
            object offer)
        {
            int callerId = GetCurrentUserId();

            await ValidateParticipants(conversationId, callerId, receiverId);

            await Clients.User(receiverId.ToString()).SendAsync(
                "ReceiveOffer",
                new
                {
                    conversationId,
                    callerId,
                    offer
                });
        }

        // WebRTC Answer bhejna
        public async Task SendAnswer(
            int conversationId,
            int receiverId,
            object answer)
        {
            int callerId = GetCurrentUserId();

            await ValidateParticipants(conversationId, callerId, receiverId);

            await Clients.User(receiverId.ToString()).SendAsync(
                "ReceiveAnswer",
                new
                {
                    conversationId,
                    callerId,
                    answer
                });
        }

        // ICE Candidate bhejna
        public async Task SendIceCandidate(
            int conversationId,
            int receiverId,
            object candidate)
        {
            int callerId = GetCurrentUserId();

            await ValidateParticipants(conversationId, callerId, receiverId);

            await Clients.User(receiverId.ToString()).SendAsync(
                "ReceiveIceCandidate",
                new
                {
                    conversationId,
                    callerId,
                    candidate
                });
        }

        // Call end karna
        public async Task EndCall(
            int conversationId,
            int receiverId)
        {
            int callerId = GetCurrentUserId();

            await ValidateParticipants(conversationId, callerId, receiverId);

            // Notify every active connection of BOTH participants. The caller may
            // have other tabs/devices playing ringback, and the receiver may be
            // ringing on a different page. A hang-up must stop sound everywhere.
            await Clients.Users(new[] { callerId.ToString(), receiverId.ToString() }).SendAsync(
                "CallEnded",
                new
                {
                    conversationId,
                    callerId,
                    receiverId
                });
        }

        // Dono users conversation ke participants hone chahiye
        private async Task ValidateParticipants(
            int conversationId,
            int user1Id,
            int user2Id)
        {
            if (user1Id == user2Id)
            {
                throw new HubException("You cannot call yourself.");
            }

            bool user1IsParticipant =
                await _chatService.IsParticipantAsync(
                    conversationId, user1Id);

            bool user2IsParticipant =
                await _chatService.IsParticipantAsync(
                    conversationId, user2Id);

            if (!user1IsParticipant || !user2IsParticipant)
            {
                throw new HubException(
                    "You are not authorized for this conversation.");
            }
        }

        private int GetCurrentUserId()
        {
            string? userId = Context.User?
                .FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (!int.TryParse(userId, out int id))
            {
                throw new HubException("User not authenticated.");
            }

            return id;
        }
    }
}
