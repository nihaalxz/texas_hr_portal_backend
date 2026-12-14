using System;
using System.Collections.Generic;

namespace TexasHrPortal.Contracts.Leave;

public record LeaveProofDto(
    long Id,
    long LeaveRequestId,
    string FileName,
    string ContentType,
    long SizeBytes,
    DateTime UploadedAt
);

public record LeaveRequestResponse(
    long Id,
    string PortalType,
    long PortalUserId,
    long? SalaryProfileId,
    string StaffName,
    string StaffEmail,
    string EmployeeCode,
    string LeaveType,
    string DurationType,
    string? HalfDaySession,
    DateTime StartDate,
    DateTime EndDate,
    decimal TotalDays,
    string Description,
    string Status,
    bool DeductFromWallet,
    string? WalletAdjustmentType,
    decimal WalletImpactAmount,
    long? WalletTransactionId,
    DateTime? WalletPostedAt,
    long? ReviewedByUserId,
    string? ReviewedByName,
    string? ReviewRemarks,
    DateTime? ReviewedAt,
    long CreatedByUserId,
    string CreatedByName,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    List<LeaveProofDto> Proofs
);

public record ReviewLeaveRequestInput(
    string Status,
    string? ReviewRemarks = null,
    bool DeductFromWallet = false,
    string? WalletAdjustmentType = "Deduction",
    decimal WalletImpactAmount = 0m,
    string? WalletRemarks = null
);

public record PostLeaveWalletImpactInput(
    string AdjustmentType = "Deduction",
    decimal Amount = 0m,
    string? Remarks = null
);

public record CancelLeaveRequestInput(
    string PortalType,
    long PortalUserId,
    string? StaffEmail = null
);
