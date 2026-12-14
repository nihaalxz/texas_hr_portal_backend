using System;
using System.Collections.Generic;

namespace TexasHrPortal.Domain.Entities;

public sealed class HrLeaveRequest
{
    public long Id { get; set; }
    public string PortalType { get; set; } = string.Empty; // Account | Sales | Operational | Other
    public long PortalUserId { get; set; }
    public long? SalaryProfileId { get; set; }
    public string StaffName { get; set; } = string.Empty;
    public string StaffEmail { get; set; } = string.Empty;
    public string EmployeeCode { get; set; } = string.Empty;

    public string LeaveType { get; set; } = "medical"; // medical | non_medical
    public string DurationType { get; set; } = "full_day"; // half_day | full_day | custom
    public string? HalfDaySession { get; set; } // morning | afternoon
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public decimal TotalDays { get; set; } = 1m;
    public string Description { get; set; } = string.Empty;

    public string Status { get; set; } = "Pending"; // Pending | Approved | Rejected | Cancelled

    // Salary Wallet impact
    public bool DeductFromWallet { get; set; }
    public string? WalletAdjustmentType { get; set; } // Deduction | Adjustment | ExtraIncentive
    public decimal WalletImpactAmount { get; set; }
    public long? WalletTransactionId { get; set; }
    public DateTime? WalletPostedAt { get; set; }

    // Review & audit
    public long? ReviewedByUserId { get; set; }
    public string? ReviewedByName { get; set; }
    public string? ReviewRemarks { get; set; }
    public DateTime? ReviewedAt { get; set; }

    public long CreatedByUserId { get; set; }
    public string CreatedByName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public List<HrLeaveProof> Proofs { get; set; } = new();
}
