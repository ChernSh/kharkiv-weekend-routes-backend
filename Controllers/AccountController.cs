using kharkiv_weekend_routes_backend.DBContext;
using kharkiv_weekend_routes_backend.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace kharkiv_weekend_routes_backend.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AccountController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IConfiguration _config;
        private readonly PasswordHasher<User> _hasher = new();

        public AccountController(AppDbContext context, IConfiguration config)
        {
            _context = context;
            _config = config;
        }

        [HttpPost("register")]
        public async Task<AuthResultModel> Register(RegisterModel model)
        {
            string email = model.Email.Trim().ToLower();

            if (await _context.Users.AnyAsync(u => u.Email == email))
            {
                throw new InvalidOperationException("Email already exists.");
            }

            User user = new()
            {
                Email = email,
                DisplayName = model.DisplayName.Trim(),
                Role = "User"
            };
            user.PasswordHash = _hasher.HashPassword(user, model.Password);

            _context.Users.Add(user);
            await _context.SaveChangesAsync();

            return BuildAuthResult(user);
        }

        [HttpPost("login")]
        public async Task<AuthResultModel> Login(LoginModel model)
        {
            string email = model.Email.Trim().ToLower();
            User? user = await _context.Users.FirstOrDefaultAsync(u => u.Email == email);

            if (user is null)
            {
                throw new UnauthorizedAccessException("Invalid email or password.");
            }

            PasswordVerificationResult check = _hasher.VerifyHashedPassword(user, user.PasswordHash, model.Password);
            if (check == PasswordVerificationResult.Failed)
            {
                throw new UnauthorizedAccessException("Invalid email or password.");
            }

            return BuildAuthResult(user);
        }

        [HttpPost("refresh")]
        public async Task<AuthResultModel> Refresh(RefreshRequestModel model)
        {
            if (string.IsNullOrWhiteSpace(model.RefreshToken))
            {
                throw new UnauthorizedAccessException("Refresh token is required.");
            }

            User? user = await _context.Users
                .FirstOrDefaultAsync(u => u.RefreshToken == model.RefreshToken);

            if (user is null || user.RefreshTokenExpiresAt is null || user.RefreshTokenExpiresAt <= DateTime.UtcNow)
            {
                throw new UnauthorizedAccessException("Invalid or expired refresh token.");
            }

            AssignRefreshToken(user);
            await _context.SaveChangesAsync();

            return BuildAuthResult(user);
        }

        [Authorize]
        [HttpPost("logout")]
        public async Task<object> Logout()
        {
            string? idValue = User.FindFirst("sub")?.Value;
            if (int.TryParse(idValue, out int userId))
            {
                User? user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId);
                if (user is not null)
                {
                    user.RefreshToken = null;
                    user.RefreshTokenExpiresAt = null;
                    await _context.SaveChangesAsync();
                }
            }

            return new { message = "Logged out." };
        }

        [Authorize]
        [HttpGet("me")]
        public async Task<object> Me()
        {
            int userId = GetRequiredUserId();
            User? user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId);
            if (user is null)
            {
                throw new KeyNotFoundException("User not found.");
            }

            int createdRoutesCount = await _context.Routes.CountAsync(r => r.CreatedByUserId == userId);
            int favoritesCount = await _context.FavoriteRoutes.CountAsync(f => f.UserId == userId);

            return new
            {
                id = user.Id,
                email = user.Email,
                name = user.DisplayName,
                role = user.Role,
                bio = user.Bio,
                avatarUrl = user.AvatarUrl,
                createdAt = user.CreatedAt,
                createdRoutesCount,
                favoritesCount
            };
        }

        [Authorize]
        [HttpPut("me")]
        public async Task<object> UpdateProfile([FromBody] User input)
        {
            int userId = GetRequiredUserId();

            User? user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId);
            if (user is null)
            {
                throw new KeyNotFoundException("User not found.");
            }

            if (!string.IsNullOrWhiteSpace(input.DisplayName))
            {
                user.DisplayName = input.DisplayName.Trim();
            }

            user.Bio = string.IsNullOrWhiteSpace(input.Bio) ? null : input.Bio.Trim();
            user.AvatarUrl = string.IsNullOrWhiteSpace(input.AvatarUrl) ? null : input.AvatarUrl.Trim();

            await _context.SaveChangesAsync();

            return new
            {
                id = user.Id,
                email = user.Email,
                name = user.DisplayName,
                role = user.Role,
                bio = user.Bio,
                avatarUrl = user.AvatarUrl
            };
        }

        [Authorize]
        [HttpPost("avatar")]
        public async Task<object> UploadAvatar(IFormFile file)
        {
            if (file is null || file.Length == 0)
            {
                throw new ArgumentException("File is required.");
            }

            if (file.Length > 2 * 1024 * 1024)
            {
                throw new ArgumentException("Max file size is 2 MB.");
            }

            string ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (ext is not (".jpg" or ".jpeg" or ".png" or ".webp"))
            {
                throw new ArgumentException("Unsupported image format.");
            }

            int userId = GetRequiredUserId();
            User? user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId);
            if (user is null)
            {
                throw new KeyNotFoundException("User not found.");
            }

            string root = Directory.GetCurrentDirectory();
            string dir = Path.Combine(root, "wwwroot", "avatars");
            Directory.CreateDirectory(dir);

            if (!string.IsNullOrWhiteSpace(user.AvatarUrl) && user.AvatarUrl.StartsWith("/avatars/", StringComparison.OrdinalIgnoreCase))
            {
                string oldFileName = Path.GetFileName(user.AvatarUrl);
                string oldFullPath = Path.Combine(dir, oldFileName);
                if (System.IO.File.Exists(oldFullPath))
                {
                    System.IO.File.Delete(oldFullPath);
                }
            }

            string fileName = $"{userId}_{Guid.NewGuid():N}{ext}";
            string fullPath = Path.Combine(dir, fileName);

            await using FileStream stream = new(fullPath, FileMode.Create);
            await file.CopyToAsync(stream);

            user.AvatarUrl = $"/avatars/{fileName}";
            await _context.SaveChangesAsync();

            return new { avatarUrl = user.AvatarUrl };
        }


        [Authorize]
        [HttpGet("my-routes")]
        public async Task<object> MyRoutes()
        {
            int userId = GetRequiredUserId();

            return await _context.Routes
                .Where(r => r.CreatedByUserId == userId)
                .OrderByDescending(r => r.Id)
                .Select(r => new
                {
                    r.Id,
                    r.Title,
                    r.Summary,
                    r.District,
                    r.Difficulty,
                    r.DurationMinutes,
                    r.DistanceKm,
                    r.CoverImageUrl
                })
                .ToListAsync();
        }

        [Authorize]
        [HttpPost("change-password")]
        public async Task<object> ChangePassword([FromBody] ChangePasswordRequest body)
        {
            int userId = GetRequiredUserId();

            User? user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId);
            if (user is null)
            {
                throw new KeyNotFoundException("User not found.");
            }

            if (string.IsNullOrWhiteSpace(body.CurrentPassword) || string.IsNullOrWhiteSpace(body.NewPassword))
            {
                throw new ArgumentException("Current and new passwords are required.");
            }

            PasswordVerificationResult check = _hasher.VerifyHashedPassword(user, user.PasswordHash, body.CurrentPassword);
            if (check == PasswordVerificationResult.Failed)
            {
                throw new UnauthorizedAccessException("Current password is incorrect.");
            }

            user.PasswordHash = _hasher.HashPassword(user, body.NewPassword);
            user.RefreshToken = null;
            user.RefreshTokenExpiresAt = null;

            await _context.SaveChangesAsync();

            return new { changed = true };
        }

        private void AssignRefreshToken(User user)
        {
            int refreshDays = int.TryParse(_config["Jwt:RefreshTokenDays"], out int days) ? days : 7;
            byte[] bytes = RandomNumberGenerator.GetBytes(64);
            user.RefreshToken = Convert.ToBase64String(bytes);
            user.RefreshTokenExpiresAt = DateTime.UtcNow.AddDays(refreshDays);
        }

        private AuthResultModel BuildAuthResult(User user)
        {
            string jwtKey = _config["Jwt:Key"] ?? throw new InvalidOperationException("Jwt:Key is not configured.");
            string issuer = _config["Jwt:Issuer"] ?? "KharkivRoutesApi";
            string audience = _config["Jwt:Audience"] ?? "KharkivRoutesClient";
            int expiresHours = int.TryParse(_config["Jwt:ExpiresHours"], out int hours) ? hours : 2;

            DateTime expiresAt = DateTime.UtcNow.AddHours(expiresHours);

            Claim[] claims =
            [
                new("sub", user.Id.ToString()),
                new("email", user.Email),
                new("name", user.DisplayName),
                new("role", user.Role)
            ];

            SymmetricSecurityKey key = new(Encoding.UTF8.GetBytes(jwtKey));
            SigningCredentials credentials = new(key, SecurityAlgorithms.HmacSha256);

            JwtSecurityToken token = new(
                issuer: issuer,
                audience: audience,
                claims: claims,
                expires: expiresAt,
                signingCredentials: credentials
            );

            return new AuthResultModel
            {
                Token = new JwtSecurityTokenHandler().WriteToken(token),
                ExpiresAt = expiresAt,
                Email = user.Email,
                DisplayName = user.DisplayName,
                Role = user.Role
            };
        }

        private int GetRequiredUserId()
        {
            string? sub = User.FindFirst("sub")?.Value;
            if (!int.TryParse(sub, out int userId))
            {
                throw new UnauthorizedAccessException("Invalid token.");
            }

            return userId;
        }

        public class ChangePasswordRequest
        {
            public string CurrentPassword { get; set; } = string.Empty;
            public string NewPassword { get; set; } = string.Empty;
        }
    }
}
