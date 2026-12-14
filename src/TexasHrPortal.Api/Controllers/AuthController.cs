using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TexasHrPortal.Application.Interfaces;
using TexasHrPortal.Contracts.Auth;
using TexasHrPortal.Domain.Entities;

namespace TexasHrPortal.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class AuthController : ApiControllerBase
{
    private readonly IHrDbContext _db;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ITokenService _tokenService;

    public AuthController(
        IHrDbContext db,
        IPasswordHasher passwordHasher,
        ITokenService tokenService)
    {
        _db = db;
        _passwordHasher = passwordHasher;
        _tokenService = tokenService;
    }

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
        {
            return BadRequest(new { Message = "Email and password are required." });
        }

        var emailNormalized = request.Email.Trim().ToLowerInvariant();
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == emailNormalized, ct);
        if (user == null || !_passwordHasher.VerifyPassword(request.Password, user.PasswordHash))
        {
            return Unauthorized(new { Message = "Invalid credentials." });
        }

        if (!user.IsActive)
        {
            return StatusCode(403, new { Message = "User account is inactive." });
        }

        var now = DateTime.UtcNow;
        user.LastLoginAt = now;
        user.LastLoginIp = HttpContext.Connection.RemoteIpAddress?.ToString();
        user.UpdatedAt = now;

        var (accessToken, refreshToken) = _tokenService.GenerateTokens(user);
        _db.RefreshTokens.Add(new HrRefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = HashToken(refreshToken),
            CreatedAt = now,
            ExpiresAt = now.AddDays(7)
        });

        await _db.SaveChangesAsync(ct);

        return Ok(new LoginResponse(
            AccessToken: accessToken,
            RefreshToken: refreshToken,
            Id: user.Id,
            Role: user.Role,
            Name: user.Name,
            Email: user.Email
        ));
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    public async Task<IActionResult> Refresh([FromBody] RefreshTokenRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            return BadRequest(new { Message = "Refresh token is required." });
        }

        var hash = HashToken(request.RefreshToken);
        var existing = await _db.RefreshTokens.FirstOrDefaultAsync(r => r.TokenHash == hash, ct);
        if (existing == null)
        {
            return Unauthorized(new { Message = "Invalid refresh token." });
        }

        if (existing.IsRevoked)
        {
            var activeTokens = await _db.RefreshTokens
                .Where(r => r.UserId == existing.UserId && !r.RevokedAt.HasValue)
                .ToListAsync(ct);
            var revokedAt = DateTime.UtcNow;
            foreach (var t in activeTokens) t.RevokedAt = revokedAt;
            await _db.SaveChangesAsync(ct);
            return Unauthorized(new { Message = "Refresh token reuse detected. Please log in again." });
        }

        if (existing.IsExpired)
        {
            return Unauthorized(new { Message = "Refresh token expired." });
        }

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == existing.UserId, ct);
        if (user == null || !user.IsActive)
        {
            return Unauthorized(new { Message = "User account not found or inactive." });
        }

        var now = DateTime.UtcNow;
        var (accessToken, newRefresh) = _tokenService.GenerateTokens(user);
        var nextId = Guid.NewGuid();
        existing.RevokedAt = now;
        existing.ReplacedByTokenId = nextId;

        _db.RefreshTokens.Add(new HrRefreshToken
        {
            Id = nextId,
            UserId = user.Id,
            TokenHash = HashToken(newRefresh),
            CreatedAt = now,
            ExpiresAt = now.AddDays(7)
        });

        await _db.SaveChangesAsync(ct);

        return Ok(new LoginResponse(
            AccessToken: accessToken,
            RefreshToken: newRefresh,
            Id: user.Id,
            Role: user.Role,
            Name: user.Name,
            Email: user.Email
        ));
    }

    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout([FromBody] LogoutRequest? request = null, CancellationToken ct = default)
    {
        var userId = GetCurrentUserId();
        var now = DateTime.UtcNow;

        if (!string.IsNullOrWhiteSpace(request?.RefreshToken))
        {
            var hash = HashToken(request.RefreshToken);
            var token = await _db.RefreshTokens.FirstOrDefaultAsync(r => r.TokenHash == hash && r.UserId == userId, ct);
            if (token != null && !token.RevokedAt.HasValue)
            {
                token.RevokedAt = now;
            }
        }
        else if (userId > 0)
        {
            var tokens = await _db.RefreshTokens
                .Where(r => r.UserId == userId && !r.RevokedAt.HasValue)
                .ToListAsync(ct);
            foreach (var t in tokens) t.RevokedAt = now;
        }

        await _db.SaveChangesAsync(ct);
        return Ok(new { Message = "Logged out." });
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<IActionResult> Me(CancellationToken ct = default)
    {
        var userId = GetCurrentUserId();
        if (userId <= 0) return Unauthorized();

        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user == null || !user.IsActive) return Unauthorized();

        return Ok(new HrUserMeResponse(user.Id, user.Name, user.Email, user.Role, user.IsActive, user.LastLoginAt));
    }

    private static string HashToken(string rawToken)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexString(bytes);
    }
}
