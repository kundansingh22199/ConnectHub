using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using ConnectHub.Domain.Entities;
using ConnectHub.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ConnectHub.Web.Controllers
{
    [Authorize]
    [Route("Push")]
    public class PushController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly IConfiguration _configuration;

        public PushController(ApplicationDbContext db, IConfiguration configuration)
        {
            _db = db;
            _configuration = configuration;
        }

        [HttpGet("PublicKey")]
        public IActionResult PublicKey()
        {
            var key = _configuration["Vapid:PublicKey"];
            if (string.IsNullOrWhiteSpace(key))
                return StatusCode(StatusCodes.Status503ServiceUnavailable,
                    new { message = "Push notifications are not configured on the server yet." });

            return Ok(new { publicKey = key });
        }

        [HttpPost("Subscribe")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Subscribe([FromBody] PushSubscriptionRequest request)
        {
            int userId = GetCurrentUserId();
            if (request == null ||
                string.IsNullOrWhiteSpace(request.Endpoint) ||
                string.IsNullOrWhiteSpace(request.P256DH) ||
                string.IsNullOrWhiteSpace(request.Auth) ||
                !Uri.TryCreate(request.Endpoint, UriKind.Absolute, out var endpoint) ||
                endpoint.Scheme != Uri.UriSchemeHttps ||
                request.Endpoint.Length > 2048 ||
                request.P256DH.Length > 500 ||
                request.Auth.Length > 500)
                return BadRequest(new { message = "Invalid push subscription." });

            var endpointHash = Convert.ToHexString(
                SHA256.HashData(Encoding.UTF8.GetBytes(request.Endpoint)));

            var saved = await _db.DevicePushSubscriptions
                .FirstOrDefaultAsync(x => x.EndpointHash == endpointHash);

            if (saved == null)
            {
                saved = new DevicePushSubscription
                {
                    UserId = userId,
                    Endpoint = request.Endpoint,
                    EndpointHash = endpointHash,
                    P256DH = request.P256DH,
                    Auth = request.Auth
                };
                _db.DevicePushSubscriptions.Add(saved);
            }
            else
            {
                saved.UserId = userId;
                saved.Endpoint = request.Endpoint;
                saved.EndpointHash = endpointHash;
                saved.P256DH = request.P256DH;
                saved.Auth = request.Auth;
                saved.UpdatedAt = DateTime.UtcNow;
            }

            await _db.SaveChangesAsync();
            return Ok(new { success = true });
        }

        [HttpPost("Unsubscribe")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Unsubscribe([FromBody] UnsubscribeRequest request)
        {
            int userId = GetCurrentUserId();
            if (string.IsNullOrWhiteSpace(request?.Endpoint))
                return BadRequest();

            var saved = await _db.DevicePushSubscriptions
                .FirstOrDefaultAsync(x => x.UserId == userId && x.Endpoint == request.Endpoint);
            if (saved != null)
            {
                _db.DevicePushSubscriptions.Remove(saved);
                await _db.SaveChangesAsync();
            }

            return Ok(new { success = true });
        }

        private int GetCurrentUserId()
        {
            if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int id))
                throw new UnauthorizedAccessException();
            return id;
        }

        public class PushSubscriptionRequest
        {
            public string Endpoint { get; set; } = string.Empty;
            public string P256DH { get; set; } = string.Empty;
            public string Auth { get; set; } = string.Empty;
        }

        public class UnsubscribeRequest
        {
            public string Endpoint { get; set; } = string.Empty;
        }
    }
}
