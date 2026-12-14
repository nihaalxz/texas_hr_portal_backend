using System;

namespace TexasHrPortal.Contracts.Auth;

public record LoginRequest(string Email, string Password);

public record RefreshTokenRequest(string RefreshToken);

public record LogoutRequest(string? RefreshToken = null);

public record LoginResponse(
    string AccessToken,
    string RefreshToken,
    long Id,
    string Role,
    string Name,
    string Email
);

public record HrUserMeResponse(
    long Id,
    string Name,
    string Email,
    string Role,
    bool IsActive,
    DateTime? LastLoginAt
);
