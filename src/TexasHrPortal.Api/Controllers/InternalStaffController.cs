using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TexasHrPortal.Application.Interfaces;
using TexasHrPortal.Contracts.Users;
using TexasHrPortal.Domain.Entities;
using TexasHrPortal.Infrastructure.Options;

namespace TexasHrPortal.Api.Controllers;

[ApiController]
[Route("api/internal")]
[AllowAnonymous]
public sealed class InternalStaffController : ControllerBase
{
    private static readonly HashSet<string> AllowedRoles = new(StringComparer.OrdinalIgnoreCase)
    {
        "hr_admin", "hr_manager", "hr_viewer"
    };

    private readonly IHrDbContext _db;
    private readonly IPasswordHasher _passwordHasher;
    private readonly SyncOptions _syncOptions;

    public InternalStaffController(
        IHrDbContext db,
        IPasswordHasher passwordHasher,
        IOptions<SyncOptions> syncOptions)
    {
        _db = db;
        _passwordHasher = passwordHasher;
        _syncOptions = syncOptions.Value;
    }

    [HttpGet("staff-list")]
    public async Task<ActionResult<List<InternalHrStaffResponse>>> GetStaffList(CancellationToken ct = default)
    {
        if (!IsAuthorizedSyncRequest())
            return Unauthorized(new { Message = "Missing or invalid X-SYNC-KEY." });

        var users = await _db.Users
            .AsNoTracking()
            .OrderByDescending(u => u.CreatedAt)
            .Select(u => new InternalHrStaffResponse(
                u.Id,
                u.Name,
                u.Email,
                u.Role,
                u.IsActive,
                u.LastLoginAt,
                u.LastLoginIp,
                u.CreatedAt,
                u.UpdatedAt))
            .ToListAsync(ct);

        return Ok(users);
    }

    [HttpPost("staff-sync")]
    public async Task<ActionResult<InternalHrStaffResponse>> SyncStaff(
        [FromBody] SyncHrStaffRequest request,
        CancellationToken ct = default)
    {
        if (!IsAuthorizedSyncRequest())
            return Unauthorized(new { Message = "Missing or invalid X-SYNC-KEY." });

        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.Email))
            return BadRequest(new { Message = "Name and Email are required." });

        var role = NormalizeRole(request.Role);
        if (role == null)
            return BadRequest(new { Message = "Invalid HR role. Allowed: hr_admin, hr_manager, hr_viewer." });

        var email = request.Email.Trim().ToLowerInvariant();
        var now = DateTime.UtcNow;

        var existing = await _db.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == email, ct);
        if (existing != null)
        {
            existing.Name = request.Name.Trim();
            existing.Role = role;
            existing.IsActive = request.IsActive;
            if (!string.IsNullOrWhiteSpace(request.Password))
            {
                if (request.Password.Trim().Length < 6)
                    return BadRequest(new { Message = "Password must be at least 6 characters." });
                existing.PasswordHash = _passwordHasher.HashPassword(request.Password.Trim());
            }
            existing.UpdatedAt = now;
            await _db.SaveChangesAsync(ct);

            return Ok(ToDto(existing));
        }

        if (string.IsNullOrWhiteSpace(request.Password) || request.Password.Trim().Length < 6)
            return BadRequest(new { Message = "Password of at least 6 characters is required when creating an HR user." });

        var created = new HrUser
        {
            Name = request.Name.Trim(),
            Email = email,
            PasswordHash = _passwordHasher.HashPassword(request.Password.Trim()),
            Role = role,
            IsActive = request.IsActive,
            CreatedAt = now,
            UpdatedAt = now
        };

        _db.Users.Add(created);
        await _db.SaveChangesAsync(ct);

        return Ok(ToDto(created));
    }

    [HttpPut("staff/{id:long}/status")]
    public async Task<ActionResult<InternalHrStaffResponse>> UpdateStatus(
        [FromRoute] long id,
        [FromBody] UpdateHrUserStatusRequest request,
        CancellationToken ct = default)
    {
        if (!IsAuthorizedSyncRequest())
            return Unauthorized(new { Message = "Missing or invalid X-SYNC-KEY." });

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == id, ct);
        if (user == null)
            return NotFound(new { Message = $"HR user #{id} not found." });

        user.IsActive = request.IsActive;
        user.UpdatedAt = DateTime.UtcNow;
        if (!request.IsActive)
        {
            var activeTokens = await _db.RefreshTokens
                .Where(r => r.UserId == user.Id && !r.RevokedAt.HasValue)
                .ToListAsync(ct);
            var revokedAt = DateTime.UtcNow;
            foreach (var token in activeTokens)
            {
                token.RevokedAt = revokedAt;
            }
        }
        await _db.SaveChangesAsync(ct);

        return Ok(ToDto(user));
    }

    [HttpPut("staff/{id:long}/password")]
    public async Task<ActionResult<InternalHrStaffResponse>> ResetPassword(
        [FromRoute] long id,
        [FromBody] UpdateHrStaffPasswordRequest request,
        CancellationToken ct = default)
    {
        if (!IsAuthorizedSyncRequest())
            return Unauthorized(new { Message = "Missing or invalid X-SYNC-KEY." });

        if (string.IsNullOrWhiteSpace(request.NewPassword) || request.NewPassword.Trim().Length < 6)
            return BadRequest(new { Message = "Password must be at least 6 characters." });

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == id, ct);
        if (user == null)
            return NotFound(new { Message = $"HR user #{id} not found." });

        var now = DateTime.UtcNow;
        user.PasswordHash = _passwordHasher.HashPassword(request.NewPassword.Trim());
        user.UpdatedAt = now;

        var activeTokens = await _db.RefreshTokens
            .Where(r => r.UserId == user.Id && !r.RevokedAt.HasValue)
            .ToListAsync(ct);
        foreach (var token in activeTokens)
        {
            token.RevokedAt = now;
        }

        await _db.SaveChangesAsync(ct);

        return Ok(ToDto(user));
    }

    [HttpPut("staff/{id:long}/role")]
    public async Task<ActionResult<InternalHrStaffResponse>> UpdateRole(
        [FromRoute] long id,
        [FromBody] UpdateHrUserRoleRequest request,
        CancellationToken ct = default)
    {
        if (!IsAuthorizedSyncRequest())
            return Unauthorized(new { Message = "Missing or invalid X-SYNC-KEY." });

        var role = NormalizeRole(request.Role);
        if (role == null)
            return BadRequest(new { Message = "Invalid HR role. Allowed: hr_admin, hr_manager, hr_viewer." });

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == id, ct);
        if (user == null)
            return NotFound(new { Message = $"HR user #{id} not found." });

        user.Role = role;
        user.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        return Ok(ToDto(user));
    }

    [HttpPut("staff/{id:long}/email")]
    public async Task<ActionResult<InternalHrStaffResponse>> UpdateEmail(
        [FromRoute] long id,
        [FromBody] UpdateHrStaffEmailRequest request,
        CancellationToken ct = default)
    {
        if (!IsAuthorizedSyncRequest())
            return Unauthorized(new { Message = "Missing or invalid X-SYNC-KEY." });

        if (string.IsNullOrWhiteSpace(request.NewEmail))
            return BadRequest(new { Message = "NewEmail is required." });

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == id, ct);
        if (user == null)
            return NotFound(new { Message = $"HR user #{id} not found." });

        var cleanEmail = request.NewEmail.Trim().ToLowerInvariant();
        var duplicate = await _db.Users.AsNoTracking().AnyAsync(u => u.Email.ToLower() == cleanEmail && u.Id != id, ct);
        if (duplicate)
            return Conflict(new { Message = $"HR user with email '{request.NewEmail}' already exists." });

        user.Email = cleanEmail;
        user.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        return Ok(ToDto(user));
    }

    private bool IsAuthorizedSyncRequest()
    {
        var expected = _syncOptions.ApiKey;
        if (string.IsNullOrWhiteSpace(expected)) return false;

        if (!Request.Headers.TryGetValue("X-SYNC-KEY", out var providedValues))
            return false;

        var provided = providedValues.ToString();
        if (string.IsNullOrWhiteSpace(provided)) return false;

        var expectedBytes = Encoding.UTF8.GetBytes(expected);
        var providedBytes = Encoding.UTF8.GetBytes(provided);
        return expectedBytes.Length == providedBytes.Length
            && CryptographicOperations.FixedTimeEquals(expectedBytes, providedBytes);
    }

    private static string? NormalizeRole(string? rawRole)
    {
        if (string.IsNullOrWhiteSpace(rawRole)) return "hr_manager";
        var normalized = rawRole.Trim().ToLowerInvariant().Replace(" ", "_");
        return AllowedRoles.Contains(normalized) ? normalized : null;
    }

    private static InternalHrStaffResponse ToDto(HrUser u)
        => new(u.Id, u.Name, u.Email, u.Role, u.IsActive, u.LastLoginAt, u.LastLoginIp, u.CreatedAt, u.UpdatedAt);
}
