using System;

namespace TexasHrPortal.Domain.Entities;

public sealed class HrStaffReminderCompletion
{
    public long Id { get; set; }
    public long ReminderId { get; set; }
    public string PortalType { get; set; } = string.Empty;
    public long PortalUserId { get; set; }
    public string StaffName { get; set; } = string.Empty;
    public string StaffEmail { get; set; } = string.Empty;
    public int PeriodYear { get; set; }
    public int PeriodMonth { get; set; }
    public long CompletedByUserId { get; set; }
    public string CompletedByName { get; set; } = string.Empty;
    public DateTime CompletedAt { get; set; } = DateTime.UtcNow;
    public string? Notes { get; set; }

    public HrStaffReminder? Reminder { get; set; }
}
