
using ConnectHub.Application.DTOs;
using ConnectHub.Domain.Entities;

namespace ConnectHub.Application.Interfaces
{
    public interface IAuthService
    {
        Task<bool> RegisterAsync(RegisterRequest request);

        Task<User?> LoginAsync(LoginRequest request);

        Task<ProfileResponse?> GetProfileAsync(int userId);

        Task<bool> UpdateProfileAsync(int userId, UpdateProfileRequest request);

        Task<bool> UpdateProfileImageAsync(int userId, string imageUrl);
    }
}
