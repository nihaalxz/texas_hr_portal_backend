using System;
using System.Collections.Generic;

namespace TexasHrPortal.Contracts.Payroll;

public record StaffUserLookupResponse(
    string PortalType,
    long PortalUserId,
    string Name,
    string Email,
    string? Role
);

public record CreateSalaryProfileRequest(
    string PortalType,
    long PortalUserId,
    string? EmployeeCode = null,
    decimal BasicSalary = 0m,
    decimal DefaultMonthlyIncentive = 0m,
    string? Currency = "BHD",
    DateTime EffectiveFrom = default,
    string? Remarks = null,
    decimal? OpeningBalance = null,
    string? EmployeeName = null,
    string? EmployeeEmail = null,
    string? Designation = null
);

public record UpdateSalaryProfileRequest(
    decimal NewBasicSalary,
    decimal NewMonthlyIncentive,
    string Reason,
    DateTime EffectiveDate,
    string? Remarks
);

public record UpdateSalaryProfileStatusRequest(
    string Status,
    string? Remarks = null
);

public record SalaryProfileResponse(
    long Id,
    string PortalType,
    long PortalUserId,
    string EmployeeName,
    string EmployeeEmail,
    string EmployeeCode,
    decimal BasicSalary,
    decimal DefaultMonthlyIncentive,
    string Currency,
    DateTime EffectiveFrom,
    DateTime? EffectiveTo,
    string Status,
    string? Remarks,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    decimal Wallet = 0m,
    string? Designation = null
);

public record SalaryRevisionResponse(
    long Id,
    long SalaryProfileId,
    decimal OldBasicSalary,
    decimal NewBasicSalary,
    decimal OldMonthlyIncentive,
    decimal NewMonthlyIncentive,
    string Reason,
    DateTime EffectiveDate,
    long ChangedBy,
    DateTime CreatedAt
);

public record CreateSalaryPaymentRequest(
    long SalaryProfileId,
    int PayrollMonth,
    int PayrollYear,
    decimal BasicSalary,
    decimal Incentive,
    decimal Bonus,
    decimal Allowance,
    decimal Deduction,
    string? PaymentMethod = null,
    long? CashAccountId = null,
    long? BankAccountId = null,
    string? TransactionReference = null,
    DateTime PaymentDate = default,
    string? Status = "PendingAccount",
    string? Remarks = null,
    string? PayoutType = null
);

public record UpdateSalaryPaymentStatusRequest(
    string Status,
    string? Remarks
);

public record SalaryPaymentResponse(
    long Id,
    long SalaryProfileId,
    string PortalType,
    long PortalUserId,
    string EmployeeName,
    string EmployeeCode,
    int PayrollMonth,
    int PayrollYear,
    decimal BasicSalary,
    decimal Incentive,
    decimal Bonus,
    decimal Allowance,
    decimal Deduction,
    decimal NetSalary,
    string PaymentMethod,
    long? CashAccountId,
    string? CashAccountName,
    long? BankAccountId,
    string? BankAccountName,
    string TransactionReference,
    DateTime PaymentDate,
    long PaidByUserId,
    string Status,
    string? Remarks,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    string PayoutType = "SalaryPayout"
);

public record StaffWalletSummaryResponse(
    long SalaryProfileId,
    string PortalType,
    long PortalUserId,
    string EmployeeName,
    string EmployeeEmail,
    string EmployeeCode,
    decimal BasicSalary,
    decimal DefaultMonthlyIncentive,
    string Currency,
    decimal Wallet,
    string WalletStatus,
    DateTime EffectiveFrom,
    string Status,
    int? LastAccruedMonth,
    int? LastAccruedYear,
    DateTime? LastTransactionAt,
    string? Designation = null,
    decimal PeriodAdvances = 0m,
    decimal PeriodPaidAmount = 0m
);

public record StaffWalletsDashboardResponse(
    decimal TotalOwedToStaff,
    decimal TotalAdvancesPaid,
    decimal NetWalletBalance,
    int OwedStaffCount,
    int AdvanceStaffCount,
    int SettledStaffCount,
    List<StaffWalletSummaryResponse> Wallets,
    decimal TotalPeriodAdvances = 0m,
    int PeriodAdvanceStaffCount = 0,
    decimal TotalPeriodPaidAmount = 0m,
    int PeriodPaidStaffCount = 0
);

public record StaffWalletTransactionResponse(
    long Id,
    long SalaryProfileId,
    string TransactionType,
    decimal Amount,
    decimal BalanceBefore,
    decimal BalanceAfter,
    int? PayrollMonth,
    int? PayrollYear,
    long? SalaryPaymentId,
    long? FinancialTransactionId,
    string Description,
    string? Remarks,
    long CreatedBy,
    DateTime CreatedAt
);

public record StaffWalletStatementResponse(
    StaffWalletSummaryResponse Profile,
    List<StaffWalletTransactionResponse> Transactions
);

public record WalletAdjustmentRequest(
    string AdjustmentType,
    decimal Amount,
    string Description,
    int? PayrollMonth = null,
    int? PayrollYear = null,
    string? Remarks = null,
    DateTime? TransactionDate = null
);

public record MonthlyAccrualPreviewItemResponse(
    long SalaryProfileId,
    string EmployeeName,
    string EmployeeCode,
    string PortalType,
    decimal BasicSalary,
    decimal DefaultMonthlyIncentive,
    decimal CurrentWallet,
    bool AlreadyAccrued,
    DateTime EffectiveFrom
);

public record MonthlyAccrualItemRequest(
    long SalaryProfileId,
    decimal ExtraIncentive = 0m,
    decimal Deduction = 0m,
    string? Remarks = null
);

public record RunMonthlyAccrualRequest(
    int PayrollMonth,
    int PayrollYear,
    List<MonthlyAccrualItemRequest>? Items = null,
    DateTime? TransactionDate = null
);

public record RunMonthlyAccrualResponse(
    int PayrollMonth,
    int PayrollYear,
    int AccruedCount,
    int SkippedCount,
    decimal TotalAccruedAmount,
    List<StaffWalletTransactionResponse> CreatedTransactions
);

public record CashAccountSourceDto(long Id, string Name, decimal CurrentBalance);
public record BankAccountSourceDto(long Id, string BankName, string AccountNumber, decimal CurrentBalance);
public record PaymentSourcesResponse(List<CashAccountSourceDto> CashAccounts, List<BankAccountSourceDto> BankAccounts);

public record HrStaffDirectoryItemResponse(
    string PortalType,
    long PortalUserId,
    string Name,
    string Email,
    string? PortalRole,
    bool HasSalaryProfile,
    long? SalaryProfileId,
    string? EmployeeCode,
    string? Designation,
    decimal BasicSalary,
    decimal DefaultMonthlyIncentive,
    decimal MonthlyPackage,
    string Currency,
    decimal Wallet,
    string? WalletStatus,
    string? ProfileStatus,
    DateTime? EffectiveFrom
);

public record HrPortalBreakdownItemResponse(
    string PortalType,
    int StaffCount,
    int ProfiledCount,
    int ActiveProfileCount,
    decimal MonthlyCommitment,
    decimal OwedToStaff,
    decimal AdvancesHeld
);

public record HrDashboardResponse(
    int TotalDirectoryStaff,
    int ActiveSalaryProfiles,
    int UnconfiguredStaffCount,
    decimal MonthlyPayrollCommitment,
    decimal TotalOwedToStaff,
    decimal TotalAdvancesPaid,
    decimal NetWalletBalance,
    int OwedStaffCount,
    int AdvanceStaffCount,
    int SettledStaffCount,
    List<HrPortalBreakdownItemResponse> PortalBreakdown,
    List<SalaryPaymentResponse> RecentPayments
);

public record HrEmployeeDossierResponse(
    SalaryProfileResponse Profile,
    StaffWalletStatementResponse Statement,
    List<SalaryRevisionResponse> Revisions,
    List<SalaryPaymentResponse> Payments
);
