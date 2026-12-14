using System;

namespace TexasHrPortal.Domain.Entities;

public class HrUser
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string Role { get; set; } = "hr_admin"; // "hr_admin" | "hr_manager" | "hr_viewer"
    public bool IsActive { get; set; } = true;
    public DateTime? LastLoginAt { get; set; }
    public string? LastLoginIp { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public bool CanManageUsers() =>
        string.Equals(Role, "hr_admin", StringComparison.OrdinalIgnoreCase);

    public bool CanWritePayroll() =>
        string.Equals(Role, "hr_admin", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(Role, "hr_manager", StringComparison.OrdinalIgnoreCase);
}
