using System.Net;
using System.Text.Json;
using ConnectHub.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using WebPush;

namespace ConnectHub.Web.Services
{
    public class PushNotificationService
    {
        private readonly ApplicationDbContext _db;
        private readonly IConfiguration _configuration;
        private readonly ILogger<PushNotificationService> _logger;

        public PushNotificationService(
            ApplicationDbContext db,
            IConfiguration configuration,
            ILogger<PushNotificationService> logger)
        {
            _db = db;
            _configuration = configuration;
            _logger = logger;
        }

        public async Task SendToUserAsync(int userId, string title, string body, int conversationId)
        {
            var publicKey = _configuration["Vapid:PublicKey"];
            var privateKey = _configuration["Vapid:PrivateKey"];
            var subject = _configuration["Vapid:Subject"];

            if (string.IsNullOrWhiteSpace(publicKey) ||
                string.IsNullOrWhiteSpace(privateKey) ||
                string.IsNullOrWhiteSpace(subject))
                return;

            try
            {
                var subscriptions = await _db.DevicePushSubscriptions
                    .Where(x => x.UserId == userId)
                    .ToListAsync();

                if (subscriptions.Count == 0) return;

                var client = new WebPushClient();
                var vapid = new VapidDetails(subject, publicKey, privateKey);
                var payload = JsonSerializer.Serialize(new
                {
                    title = string.IsNullOrWhiteSpace(title) ? "KChat" : title,
                    body = string.IsNullOrWhiteSpace(body) ? "You have a new message." : body,
                    conversationId
                });

                foreach (var saved in subscriptions)
                {
                    try
                    {
                        var subscription = new WebPush.PushSubscription(
                            saved.Endpoint, saved.P256DH, saved.Auth);
                        await client.SendNotificationAsync(subscription, payload, vapid);
                    }
                    catch (WebPushException ex) when (
                        ex.StatusCode == HttpStatusCode.Gone ||
                        ex.StatusCode == HttpStatusCode.NotFound)
                    {
                        _db.DevicePushSubscriptions.Remove(saved);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex,
                            "Unable to send KChat push notification to subscription {SubscriptionId}.",
                            saved.Id);
                    }
                }

                await _db.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                // A push provider/configuration/database failure must never break chat delivery.
                _logger.LogWarning(ex,
                    "KChat push delivery failed for user {UserId}; realtime message delivery continues.",
                    userId);
            }
        }
    }
}
