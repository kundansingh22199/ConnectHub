using ConnectHub.Application.DTOs;
using ConnectHub.Application.Interfaces;
using ConnectHub.Domain.Entities;
using ConnectHub.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ConnectHub.Infrastructure.Services
{
    public class AuthService : IAuthService
    {
        private readonly ApplicationDbContext _context;
        private readonly IPasswordHasher<User> _passwordHasher;

        public AuthService(ApplicationDbContext context, IPasswordHasher<User> passwordHasher)
        {
            _context = context;
            _passwordHasher = passwordHasher;
        }

        // User Registration
        public async Task<bool> RegisterAsync(RegisterRequest request)
        {
            string email = request.Email.Trim().ToLowerInvariant();

            // Check duplicate email
            bool emailExists = await _context.Users.AnyAsync(x => x.Email == email);

            if (emailExists)
            {
                return false;
            }

            // Create new user
            var user = new User
            {
                FullName = request.FullName.Trim(),
                Email = email,
                CreatedAt = DateTime.UtcNow,
                IsOnline = false
            };

            // Secure password hashing
            user.PasswordHash = _passwordHasher.HashPassword(user,request.Password);

            _context.Users.Add(user);

            try
            {
                await _context.SaveChangesAsync();
                return true;
            }
            catch (DbUpdateException)
            {
                // Handles duplicate email race condition
                return false;
            }
        }

        // User Login
        public async Task<User?> LoginAsync(LoginRequest request)
        {
            string email = request.Email.Trim().ToLowerInvariant();

            var user = await _context.Users
                .FirstOrDefaultAsync(x => x.Email == email);

            if (user == null)
            {
                return null;
            }

            var result = _passwordHasher.VerifyHashedPassword(
                user,
                user.PasswordHash,
                request.Password
            );

            if (result == PasswordVerificationResult.Failed)
            {
                return null;
            }

            return user;
        }

        // Get User Profile
        public async Task<ProfileResponse?> GetProfileAsync(int userId)
        {
            var user = await _context.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == userId);

            if (user == null)
                return null;

            return new ProfileResponse
            {
                Id = user.Id,
                FullName = user.FullName,
                Email = user.Email,
                ProfileImageUrl = user.ProfileImageUrl
            };
        }

        // Update User Profile
        public async Task<bool> UpdateProfileAsync(
            int userId,
            UpdateProfileRequest request)
        {
            var user = await _context.Users
                .FirstOrDefaultAsync(x => x.Id == userId);

            if (user == null)
                return false;

            user.FullName = request.FullName.Trim();
            user.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            return true;
        }
        // Update Profile Image
        public async Task<bool> UpdateProfileImageAsync(
            int userId,
            string imageUrl)
        {
            var user = await _context.Users
                .FirstOrDefaultAsync(x => x.Id == userId);

            if (user == null)
                return false;

            user.ProfileImageUrl = imageUrl;
            user.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            return true;
        }
    }
}
