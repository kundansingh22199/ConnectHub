using ConnectHub.Application.DTOs;
using ConnectHub.Application.Interfaces;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using Microsoft.AspNetCore.Hosting;

namespace ConnectHub.Web.Controllers
{
    public class ProfileController : Controller
    {
        private readonly IAuthService _authService;
        private readonly IWebHostEnvironment _environment;

        public ProfileController(
    IAuthService authService,
    IWebHostEnvironment environment)
        {
            _authService = authService;
            _environment = environment;
        }

        // Profile Page
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            int userId = GetCurrentUserId();

            if (userId == 0)
                return Challenge();

            var profile = await _authService.GetProfileAsync(userId);

            if (profile == null)
                return NotFound();

            return View(profile);
        }

        // Update Profile Page
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Update(UpdateProfileRequest request)
        {
            if (!ModelState.IsValid)
            {
                int currentUserId = GetCurrentUserId();

                var currentProfile =
                    await _authService.GetProfileAsync(currentUserId);

                if (currentProfile == null)
                    return NotFound();

                ViewBag.Error = "Please enter a valid name.";

                return View("Index", currentProfile);
            }

            int userId = GetCurrentUserId();

            if (userId == 0)
                return Challenge();

            bool result = await _authService.UpdateProfileAsync(
                userId, request);

            if (!result)
                return NotFound();

            // Update name in current authentication cookie
            var claims = new List<Claim>
            {
                new Claim(
                    ClaimTypes.NameIdentifier,
                    userId.ToString()),

                new Claim(
                    ClaimTypes.Name,
                    request.FullName.Trim()),

                new Claim(
                    ClaimTypes.Email,
                    User.FindFirstValue(ClaimTypes.Email) ?? "")
            };

            var identity = new ClaimsIdentity(
                claims,
                "Cookies");

            await HttpContext.SignInAsync(
                "Cookies",
                new ClaimsPrincipal(identity));

            TempData["Success"] = "Profile updated successfully.";

            return RedirectToAction("Index");
        }

        private int GetCurrentUserId()
        {
            var userId = User.FindFirstValue(
                ClaimTypes.NameIdentifier);

            return int.TryParse(userId, out int id) ? id : 0;
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UploadPhoto(IFormFile photo)
        {
            int userId = GetCurrentUserId();

            if (userId == 0)
                return Challenge();

            if (photo == null || photo.Length == 0)
            {
                TempData["Error"] = "Please select an image.";
                return RedirectToAction("Index");
            }

            // Maximum 2 MB
            if (photo.Length > 2 * 1024 * 1024)
            {
                TempData["Error"] = "Image size cannot exceed 2 MB.";
                return RedirectToAction("Index");
            }

            // Allowed extensions
            var allowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".webp" };

            var extension = Path.GetExtension(photo.FileName).ToLowerInvariant();

            if (!allowedExtensions.Contains(extension))
            {
                TempData["Error"] = "Only JPG, JPEG, PNG and WEBP are allowed.";
                return RedirectToAction("Index");
            }

            // Verify actual image signature
            if (!await IsValidImageAsync(photo, extension))
            {
                TempData["Error"] = "Invalid image file.";
                return RedirectToAction("Index");
            }

            // Create unique filename
            string fileName = $"{Guid.NewGuid()}{extension}";

            string folderPath = Path.Combine(
                _environment.WebRootPath,
                "uploads",
                "profiles");

            Directory.CreateDirectory(folderPath);

            string filePath = Path.Combine(folderPath, fileName);

            // Save image
            using (var stream = new FileStream(filePath, FileMode.CreateNew))
            {
                await photo.CopyToAsync(stream);
            }

            string imageUrl = $"/uploads/profiles/{fileName}";

            bool result = await _authService.UpdateProfileImageAsync(
                userId,
                imageUrl);

            if (!result)
            {
                System.IO.File.Delete(filePath);
                return NotFound();
            }

            TempData["Success"] = "Profile photo updated successfully.";

            return RedirectToAction("Index");
        }

        // Basic image signature validation
        private async Task<bool> IsValidImageAsync(
            IFormFile photo,
            string extension)
        {
            byte[] header = new byte[12];

            using (var stream = photo.OpenReadStream())
            {
                int bytesRead = await stream.ReadAsync(header, 0, header.Length);

                if (extension == ".jpg" || extension == ".jpeg")
                {
                    return bytesRead >= 3 &&
                           header[0] == 0xFF &&
                           header[1] == 0xD8 &&
                           header[2] == 0xFF;
                }

                if (extension == ".png")
                {
                    return bytesRead >= 8 &&
                           header[0] == 0x89 &&
                           header[1] == 0x50 &&
                           header[2] == 0x4E &&
                           header[3] == 0x47 &&
                           header[4] == 0x0D &&
                           header[5] == 0x0A &&
                           header[6] == 0x1A &&
                           header[7] == 0x0A;
                }

                if (extension == ".webp")
                {
                    return bytesRead >= 12 &&
                           header[0] == 'R' &&
                           header[1] == 'I' &&
                           header[2] == 'F' &&
                           header[3] == 'F' &&
                           header[8] == 'W' &&
                           header[9] == 'E' &&
                           header[10] == 'B' &&
                           header[11] == 'P';
                }
            }

            return false;
        }

    }
}
