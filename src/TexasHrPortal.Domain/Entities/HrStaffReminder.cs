using System;
using System.Collections.Generic;

namespace TexasHrPortal.Domain.Entities;

public sealed class HrStaffReminder
{
    public long Id { get; set; }
    public string TargetScope { get; set; } = "Staff"; // Staff | Portal | All
    public string? PortalType { get; set; } // Account | Sales | Operational | Other | null
    public long? PortalUserId { get; set; }
    public string StaffName { get; set; } = string.Empty;
    public string StaffEmail { get; set; } = string.Empty;
    public string EmployeeCode { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;
    public string Category { get; set; } = "Other"; // SIM Recharge | GOSI Payment | Visa Renewal | Document Renewal | Other
    public string Description { get; set; } = string.Empty;
    public string Frequency { get; set; } = "Monthly"; // Monthly | Quarterly | Yearly | OneTime
    public int? DueDayOfMonth { get; set; }
    public DateTime NextDueDate { get; set; } = DateTime.UtcNow.Date;
    public int RemindDaysBefore { get; set; } = 3;
    public bool IsActive { get; set; } = true;

    public long CreatedByUserId { get; set; }
    public string CreatedByName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public List<HrStaffReminderCompletion> Completions { get; set; } = new();
}
