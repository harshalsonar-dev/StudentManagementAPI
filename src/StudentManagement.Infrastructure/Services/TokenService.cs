using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using StudentManagement.Application.DTOs.Auth;
using StudentManagement.Application.Interfaces;
using StudentManagement.Domain.Entities;
using StudentManagement.Domain.Exceptions;
using StudentManagement.Infrastructure.Data;
using StudentManagement.Infrastructure.Identity;

namespace StudentManagement.Infrastructure.Services
{
    public class TokenService : ITokenService
    {
        private readonly IConfiguration _config;
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public TokenService(
            IConfiguration config,
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager)
        {
            _config = config;
            _context = context;
            _userManager = userManager;
        }

        public async Task<AuthResponseDto> GenerateTokensAsync(
            string userId,
            string email,
            string userName,
            IList<string> roles,
            CancellationToken cancellationToken = default)
        {
            var (response, _) = await BuildTokensAndQueueRefreshTokenAsync(userId, email, userName, roles, cancellationToken);
            await _context.SaveChangesAsync(cancellationToken);
            return response;
        }

        private async Task<(AuthResponseDto Response, string HashedRefreshToken)> BuildTokensAndQueueRefreshTokenAsync(
            string userId,
            string email,
            string userName,
            IList<string> roles,
            CancellationToken cancellationToken)
        {
            var (keyBytes, issuer, audience, accessDurationMinutes, refreshDurationDays) = GetJwtSettings();

            var jti = Guid.NewGuid().ToString();

            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, userId),
                new(ClaimTypes.Name, userName),
                new(ClaimTypes.Email, email),
                new(JwtRegisteredClaimNames.Jti, jti)
            };

            foreach (var role in roles)
            {
                claims.Add(new Claim(ClaimTypes.Role, role));
            }

            var securityKey = new SymmetricSecurityKey(keyBytes);
            var credentials = new SigningCredentials(securityKey, SecurityAlgorithms.HmacSha256);

            var accessExpiration = DateTime.UtcNow.AddMinutes(accessDurationMinutes);
            var token = new JwtSecurityToken(
                issuer: issuer,
                audience: audience,
                claims: claims,
                notBefore: DateTime.UtcNow,
                expires: accessExpiration,
                signingCredentials: credentials);

            var accessTokenString = new JwtSecurityTokenHandler().WriteToken(token);

            // Generate cryptographically random refresh token
            var rawRefreshToken = GenerateSecureRandomToken();
            var hashedRefreshToken = HashToken(rawRefreshToken);
            var refreshExpiration = DateTime.UtcNow.AddDays(refreshDurationDays);

            var refreshTokenEntity = new RefreshToken
            {
                UserId = userId,
                Token = hashedRefreshToken, // Stored securely as SHA-256 hash
                JwtId = jti,
                ExpiresOnUtc = refreshExpiration,
                CreatedOnUtc = DateTime.UtcNow
            };

            await _context.RefreshTokens.AddAsync(refreshTokenEntity, cancellationToken);

            var response = new AuthResponseDto
            {
                AccessToken = accessTokenString,
                RefreshToken = rawRefreshToken, // Return raw random token to client
                AccessTokenExpiration = accessExpiration,
                RefreshTokenExpiration = refreshExpiration,
                Email = email,
                UserName = userName,
                Roles = roles
            };

            return (response, hashedRefreshToken);
        }

        public async Task<AuthResponseDto> RefreshTokenAsync(
            string accessToken,
            string refreshToken,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(accessToken) || string.IsNullOrWhiteSpace(refreshToken))
            {
                throw new UnauthorizedAppException("Access token and refresh token are required.");
            }

            var principal = GetPrincipalFromExpiredToken(accessToken);
            if (principal == null)
            {
                throw new UnauthorizedAppException("Invalid access token.");
            }

            var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
            {
                throw new UnauthorizedAppException("User identifier not present in token.");
            }

            var hashedInputToken = HashToken(refreshToken);

            var storedRefreshToken = await _context.RefreshTokens
                .FirstOrDefaultAsync(t => t.Token == hashedInputToken, cancellationToken);

            if (storedRefreshToken == null)
            {
                throw new UnauthorizedAppException("Refresh token does not exist.");
            }

            if (storedRefreshToken.UserId != userId)
            {
                throw new UnauthorizedAppException("Refresh token does not belong to the user.");
            }

            if (storedRefreshToken.IsRevoked)
            {
                // Possible token reuse attack! Revoke all active tokens for this user for security
                var now = DateTime.UtcNow;
                var allUserTokens = await _context.RefreshTokens
                    .Where(t => t.UserId == userId && t.RevokedOnUtc == null)
                    .ToListAsync(cancellationToken);

                foreach (var t in allUserTokens)
                {
                    t.RevokedOnUtc = now;
                }
                await _context.SaveChangesAsync(cancellationToken);

                throw new UnauthorizedAppException("Refresh token was previously revoked. Compromise suspected. Please log in again.");
            }

            if (storedRefreshToken.IsExpired)
            {
                throw new UnauthorizedAppException("Refresh token has expired. Please log in again.");
            }

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
            {
                throw new NotFoundException("User", userId);
            }

            var roles = await _userManager.GetRolesAsync(user);

            // Token Rotation: revoke current refresh token and persist replacement atomically
            var (newTokens, hashedNewToken) = await BuildTokensAndQueueRefreshTokenAsync(
                user.Id,
                user.Email ?? string.Empty,
                user.UserName ?? user.Email!,
                roles,
                cancellationToken);

            storedRefreshToken.RevokedOnUtc = DateTime.UtcNow;
            storedRefreshToken.ReplacedByToken = hashedNewToken;
            await _context.SaveChangesAsync(cancellationToken);

            return newTokens;
        }

        public async Task<bool> RevokeRefreshTokenAsync(string refreshToken, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(refreshToken))
            {
                return false;
            }

            var hashedInputToken = HashToken(refreshToken);

            var token = await _context.RefreshTokens
                .FirstOrDefaultAsync(t => t.Token == hashedInputToken, cancellationToken);

            if (token == null || !token.IsActive)
            {
                return false;
            }

            token.RevokedOnUtc = DateTime.UtcNow;
            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }

        public ClaimsPrincipal? GetPrincipalFromExpiredToken(string token)
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                return null;
            }

            var (keyBytes, issuer, audience, _, _) = GetJwtSettings();

            var tokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = issuer,
                ValidateAudience = true,
                ValidAudience = audience,
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(keyBytes),
                ValidateLifetime = false, // We explicitly want to validate an expired token
                ClockSkew = TimeSpan.Zero
            };

            try
            {
                var tokenHandler = new JwtSecurityTokenHandler();
                var principal = tokenHandler.ValidateToken(token, tokenValidationParameters, out var securityToken);

                if (securityToken is not JwtSecurityToken jwtSecurityToken ||
                    !jwtSecurityToken.Header.Alg.Equals(SecurityAlgorithms.HmacSha256, StringComparison.InvariantCultureIgnoreCase))
                {
                    return null;
                }

                return principal;
            }
            catch
            {
                return null;
            }
        }

        private (byte[] KeyBytes, string Issuer, string Audience, int AccessDurationMinutes, int RefreshDurationDays) GetJwtSettings()
        {
            var key = _config["Jwt:Key"]
                ?? throw new InvalidOperationException("JWT Key is missing from configuration.");
            var issuer = _config["Jwt:Issuer"]
                ?? throw new InvalidOperationException("JWT Issuer is missing from configuration.");
            var audience = _config["Jwt:Audience"]
                ?? throw new InvalidOperationException("JWT Audience is missing from configuration.");

            var keyBytes = Encoding.UTF8.GetBytes(key);
            if (keyBytes.Length < 32)
            {
                throw new InvalidOperationException("Jwt:Key must be at least 32 characters (256 bits).");
            }

            var accessDurationMinutes = _config.GetValue<int>("Jwt:AccessTokenDurationInMinutes", 60);
            if (accessDurationMinutes <= 0)
            {
                accessDurationMinutes = 60;
            }

            var refreshDurationDays = _config.GetValue<int>("Jwt:RefreshTokenDurationInDays", 7);
            if (refreshDurationDays <= 0)
            {
                refreshDurationDays = 7;
            }

            return (keyBytes, issuer, audience, accessDurationMinutes, refreshDurationDays);
        }

        public static string HashToken(string token)
        {
            var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
            return Convert.ToHexString(bytes);
        }

        private static string GenerateSecureRandomToken()
        {
            var randomBytes = RandomNumberGenerator.GetBytes(64);
            return Convert.ToBase64String(randomBytes)
                .Replace("+", "-")
                .Replace("/", "_")
                .TrimEnd('=');
        }
    }
}
