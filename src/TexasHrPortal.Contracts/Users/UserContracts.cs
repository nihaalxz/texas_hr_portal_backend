using System;

namespace TexasHrPortal.Contracts.Users;

public record InternalHrStaffResponse(
    long Id,
    string Name,
    string Email,
    string Role,
    bool IsActive,
    DateTime? LastLoginAt,
    string? LastLoginIp,
    DateTime CreatedAt,
    DateTime UpdatedAt
);

public record SyncHrStaffRequest(
    string Name,
    string Email,
    string? Password,
    string? Role = "hr_manager",
    bool IsActive = true
);

public record UpdateHrUserStatusRequest(bool IsActive);

public record UpdateHrUserRoleRequest(string Role);

public record UpdateHrStaffEmailRequest(string NewEmail);

public record UpdateHrStaffPasswordRequest(string NewPassword);
