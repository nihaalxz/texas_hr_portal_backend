using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using TexasHrPortal.Application.Interfaces;
using TexasHrPortal.Contracts.Leave;

namespace TexasHrPortal.Application.Services;

public sealed record CreateLeaveCommand(
    string PortalType,
    long PortalUserId,
    long? SalaryProfileId,
    string StaffName,
    string StaffEmail,
    string? EmployeeCode,
    string LeaveType,
    string DurationType,
    string? HalfDaySession,
    DateTime StartDate,
    DateTime? EndDate,
    decimal? TotalDays,
    string Description,
    long CreatedByUserId,
    string CreatedByName,
    bool ApproveImmediately = false,
    bool DeductFromWallet = false,
    string? WalletAdjustmentType = "Deduction",
    decimal WalletImpactAmount = 0m,
    string? WalletRemarks = null
);

public sealed record LeaveFilterQuery(
    string? PortalType = null,
    long? PortalUserId = null,
    string? StaffEmail = null,
    string? LeaveType = null,
    string? DurationType = null,
    string? Status = null,
    string? Search = null,
    DateTime? FromDate = null,
    DateTime? ToDate = null
);

public interface ILeaveRequestService
{
    Task<List<LeaveRequestResponse>> GetLeaveRequestsAsync(LeaveFilterQuery query, CancellationToken ct = default);
    Task<LeaveRequestResponse?> GetByIdAsync(long id, CancellationToken ct = default);
    Task<LeaveRequestResponse> CreateLeaveRequestAsync(CreateLeaveCommand command, IReadOnlyList<LeaveProofUploadFile>? proofs, CancellationToken ct = default);
    Task<LeaveRequestResponse?> ReviewLeaveRequestAsync(long id, ReviewLeaveRequestInput input, long reviewerUserId, string reviewerName, CancellationToken ct = default);
    Task<LeaveRequestResponse?> PostWalletImpactAsync(long id, PostLeaveWalletImpactInput input, long actorUserId, CancellationToken ct = default);
    Task<LeaveRequestResponse?> CancelByStaffAsync(long id, CancelLeaveRequestInput input, CancellationToken ct = default);
    Task<LeaveRequestResponse?> AddProofsAsync(long id, IReadOnlyList<LeaveProofUploadFile> proofs, CancellationToken ct = default);
    Task<(Stream Stream, string FileName, string ContentType)?> OpenProofAsync(long leaveRequestId, long proofId, CancellationToken ct = default);
}
