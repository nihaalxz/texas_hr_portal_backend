using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using TexasHrPortal.Application.Interfaces;
using TexasHrPortal.Contracts.Leave;
using TexasHrPortal.Contracts.Payroll;
using TexasHrPortal.Domain.Entities;

namespace TexasHrPortal.Application.Services;

public sealed class LeaveRequestService : ILeaveRequestService
{
    private static readonly HashSet<string> AllowedPortals = new(StringComparer.OrdinalIgnoreCase)
    {
        "Account", "Sales", "Operational", "Other"
    };

    private static readonly HashSet<string> AllowedLeaveTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "medical", "non_medical"
    };

    private static readonly HashSet<string> AllowedDurations = new(StringComparer.OrdinalIgnoreCase)
    {
        "half_day", "full_day", "custom"
    };

    private static readonly HashSet<string> AllowedReviewStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Approved", "Rejected", "Cancelled"
    };

    private readonly IHrDbContext _db;
    private readonly IAccountsPortalClient _accountsClient;
    private readonly ILeaveProofStorage _proofStorage;

    public LeaveRequestService(
        IHrDbContext db,
        IAccountsPortalClient accountsClient,
        ILeaveProofStorage proofStorage)
    {
        _db = db;
        _accountsClient = accountsClient;
        _proofStorage = proofStorage;
    }

    public async Task<List<LeaveRequestResponse>> GetLeaveRequestsAsync(LeaveFilterQuery query, CancellationToken ct = default)
    {
        IQueryable<HrLeaveRequest> q = _db.LeaveRequests
            .AsNoTracking()
            .Include(x => x.Proofs);

        if (!string.IsNullOrWhiteSpace(query.PortalType) && !query.PortalType.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            var portalNorm = NormalizePortalType(query.PortalType);
            q = q.Where(x => x.PortalType.ToLower() == portalNorm.ToLower());
        }

        if (query.PortalUserId.HasValue && query.PortalUserId.Value > 0)
        {
            q = q.Where(x => x.PortalUserId == query.PortalUserId.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.StaffEmail) && (!query.PortalUserId.HasValue || query.PortalUserId.Value <= 0))
        {
            var emailNorm = query.StaffEmail.Trim().ToLowerInvariant();
            q = q.Where(x => x.StaffEmail.ToLower() == emailNorm);
        }

        if (!string.IsNullOrWhiteSpace(query.LeaveType) && !query.LeaveType.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            var lt = query.LeaveType.Trim().ToLowerInvariant();
            q = q.Where(x => x.LeaveType.ToLower() == lt);
        }

        if (!string.IsNullOrWhiteSpace(query.DurationType) && !query.DurationType.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            var dur = query.DurationType.Trim().ToLowerInvariant();
            q = q.Where(x => x.DurationType.ToLower() == dur);
        }

        if (!string.IsNullOrWhiteSpace(query.Status) && !query.Status.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            var st = query.Status.Trim().ToLowerInvariant();
            q = q.Where(x => x.Status.ToLower() == st);
        }

        if (query.FromDate.HasValue)
        {
            var from = query.FromDate.Value.Date;
            q = q.Where(x => x.StartDate >= from);
        }

        if (query.ToDate.HasValue)
        {
            var to = query.ToDate.Value.Date.AddDays(1);
            q = q.Where(x => x.StartDate < to);
        }

        var list = await q
            .OrderByDescending(x => x.CreatedAt)
            .ThenByDescending(x => x.Id)
            .ToListAsync(ct);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            list = list.Where(x =>
                x.StaffName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.StaffEmail.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.EmployeeCode.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Description.Contains(term, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        return list.Select(MapToDto).ToList();
    }

    public async Task<LeaveRequestResponse?> GetByIdAsync(long id, CancellationToken ct = default)
    {
        var entity = await _db.LeaveRequests
            .AsNoTracking()
            .Include(x => x.Proofs)
            .FirstOrDefaultAsync(x => x.Id == id, ct);

        return entity == null ? null : MapToDto(entity);
    }

    public async Task<LeaveRequestResponse> CreateLeaveRequestAsync(
        CreateLeaveCommand command,
        IReadOnlyList<LeaveProofUploadFile>? proofs,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(command.Description))
            throw new ArgumentException("Leave description is required.");

        var portalType = NormalizePortalType(command.PortalType);
        if (!AllowedPortals.Contains(portalType))
            throw new ArgumentException("Invalid PortalType. Allowed: Account, Sales, Operational, Other.");

        var leaveType = NormalizeLeaveType(command.LeaveType);
        if (!AllowedLeaveTypes.Contains(leaveType))
            throw new ArgumentException("Invalid LeaveType. Allowed: medical, non_medical.");

        var durationType = NormalizeDuration(command.DurationType);
        if (!AllowedDurations.Contains(durationType))
            throw new ArgumentException("Invalid DurationType. Allowed: half_day, full_day, custom.");

        var startDate = command.StartDate == default ? DateTime.UtcNow.Date : command.StartDate.Date;
        var endDate = (command.EndDate ?? startDate).Date;
        if (durationType != "custom")
        {
            endDate = startDate;
        }
        else if (endDate < startDate)
        {
            throw new ArgumentException("End date cannot be earlier than start date.");
        }

        var totalDays = durationType switch
        {
            "half_day" => 0.5m,
            "full_day" => 1.0m,
            _ => command.TotalDays.HasValue && command.TotalDays.Value > 0m
                ? decimal.Round(command.TotalDays.Value, 2)
                : Math.Max(0.5m, (decimal)((endDate - startDate).TotalDays + 1))
        };

        var halfDaySession = durationType == "half_day"
            ? (string.Equals(command.HalfDaySession, "afternoon", StringComparison.OrdinalIgnoreCase) ? "afternoon" : "morning")
            : null;

        var (resolvedProfileId, resolvedName, resolvedEmail, resolvedCode) = await ResolveStaffIdentityAsync(
            portalType,
            command.PortalUserId,
            command.SalaryProfileId,
            command.StaffName,
            command.StaffEmail,
            command.EmployeeCode,
            ct);

        if (string.IsNullOrWhiteSpace(resolvedName) && string.IsNullOrWhiteSpace(resolvedEmail))
            throw new ArgumentException("Staff name or email is required.");

        var now = DateTime.UtcNow;
        var entity = new HrLeaveRequest
        {
            PortalType = portalType,
            PortalUserId = command.PortalUserId,
            SalaryProfileId = resolvedProfileId,
            StaffName = string.IsNullOrWhiteSpace(resolvedName) ? resolvedEmail : resolvedName,
            StaffEmail = resolvedEmail,
            EmployeeCode = resolvedCode,
            LeaveType = leaveType,
            DurationType = durationType,
            HalfDaySession = halfDaySession,
            StartDate = startDate,
            EndDate = endDate,
            TotalDays = totalDays,
            Description = command.Description.Trim(),
            Status = command.ApproveImmediately ? "Approved" : "Pending",
            DeductFromWallet = command.DeductFromWallet,
            WalletAdjustmentType = command.DeductFromWallet ? NormalizeAdjustmentType(command.WalletAdjustmentType) : null,
            WalletImpactAmount = command.DeductFromWallet ? Math.Max(0m, command.WalletImpactAmount) : 0m,
            ReviewedByUserId = command.ApproveImmediately ? command.CreatedByUserId : null,
            ReviewedByName = command.ApproveImmediately ? command.CreatedByName : null,
            ReviewedAt = command.ApproveImmediately ? now : null,
            CreatedByUserId = command.CreatedByUserId,
            CreatedByName = string.IsNullOrWhiteSpace(command.CreatedByName) ? resolvedName : command.CreatedByName.Trim(),
            CreatedAt = now,
            UpdatedAt = now
        };

        _db.LeaveRequests.Add(entity);
        await _db.SaveChangesAsync(ct);

        if (proofs is { Count: > 0 })
        {
            await SaveProofFilesInternalAsync(entity, proofs, ct);
            await _db.SaveChangesAsync(ct);
        }

        if (command.ApproveImmediately && command.DeductFromWallet && command.WalletImpactAmount > 0m)
        {
            await ApplyWalletImpactInternalAsync(
                entity,
                NormalizeAdjustmentType(command.WalletAdjustmentType),
                command.WalletImpactAmount,
                command.WalletRemarks,
                command.CreatedByUserId,
                ct);
            await _db.SaveChangesAsync(ct);
        }

        return MapToDto(entity);
    }

    public async Task<LeaveRequestResponse?> ReviewLeaveRequestAsync(
        long id,
        ReviewLeaveRequestInput input,
        long reviewerUserId,
        string reviewerName,
        CancellationToken ct = default)
    {
        var entity = await _db.LeaveRequests
            .Include(x => x.Proofs)
            .FirstOrDefaultAsync(x => x.Id == id, ct);

        if (entity == null) return null;

        var nextStatus = NormalizeReviewStatus(input.Status);
        if (!AllowedReviewStatuses.Contains(nextStatus))
            throw new ArgumentException("Invalid review status. Allowed: Approved, Rejected, Cancelled.");

        if (entity.WalletTransactionId.HasValue && (nextStatus == "Rejected" || nextStatus == "Cancelled"))
            throw new ArgumentException("Cannot reject or cancel a leave request that has already posted a salary wallet entry.");

        entity.Status = nextStatus;
        entity.ReviewRemarks = string.IsNullOrWhiteSpace(input.ReviewRemarks) ? null : input.ReviewRemarks.Trim();
        entity.ReviewedByUserId = reviewerUserId;
        entity.ReviewedByName = reviewerName;
        entity.ReviewedAt = DateTime.UtcNow;
        entity.UpdatedAt = DateTime.UtcNow;

        if (nextStatus == "Approved" && input.DeductFromWallet && input.WalletImpactAmount > 0m && !entity.WalletTransactionId.HasValue)
        {
            var adjType = NormalizeAdjustmentType(input.WalletAdjustmentType);
            await ApplyWalletImpactInternalAsync(entity, adjType, input.WalletImpactAmount, input.WalletRemarks, reviewerUserId, ct);
        }

        await _db.SaveChangesAsync(ct);
        return MapToDto(entity);
    }

    public async Task<LeaveRequestResponse?> PostWalletImpactAsync(
        long id,
        PostLeaveWalletImpactInput input,
        long actorUserId,
        CancellationToken ct = default)
    {
        var entity = await _db.LeaveRequests
            .Include(x => x.Proofs)
            .FirstOrDefaultAsync(x => x.Id == id, ct);

        if (entity == null) return null;

        if (!string.Equals(entity.Status, "Approved", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Leave request must be Approved before posting to the staff salary wallet.");

        if (entity.WalletTransactionId.HasValue)
            throw new ArgumentException($"Salary wallet entry #{entity.WalletTransactionId.Value} has already been posted for this leave request.");

        if (input.Amount == 0m)
            throw new ArgumentException("Wallet impact amount must be non-zero.");

        var adjType = NormalizeAdjustmentType(input.AdjustmentType);
        await ApplyWalletImpactInternalAsync(entity, adjType, input.Amount, input.Remarks, actorUserId, ct);
        await _db.SaveChangesAsync(ct);

        return MapToDto(entity);
    }

    public async Task<LeaveRequestResponse?> CancelByStaffAsync(
        long id,
        CancelLeaveRequestInput input,
        CancellationToken ct = default)
    {
        var entity = await _db.LeaveRequests
            .Include(x => x.Proofs)
            .FirstOrDefaultAsync(x => x.Id == id, ct);

        if (entity == null) return null;

        var portalNorm = NormalizePortalType(input.PortalType);
        var ownsById = string.Equals(entity.PortalType, portalNorm, StringComparison.OrdinalIgnoreCase)
            && entity.PortalUserId == input.PortalUserId;
        var ownsByEmail = !string.IsNullOrWhiteSpace(input.StaffEmail)
            && string.Equals(entity.StaffEmail, input.StaffEmail.Trim(), StringComparison.OrdinalIgnoreCase);

        if (!ownsById && !ownsByEmail)
            throw new UnauthorizedAccessException("You can only cancel your own leave requests.");

        if (!string.Equals(entity.Status, "Pending", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Only Pending leave requests can be cancelled by staff.");

        entity.Status = "Cancelled";
        entity.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        return MapToDto(entity);
    }

    public async Task<LeaveRequestResponse?> AddProofsAsync(
        long id,
        IReadOnlyList<LeaveProofUploadFile> proofs,
        CancellationToken ct = default)
    {
        var entity = await _db.LeaveRequests
            .Include(x => x.Proofs)
            .FirstOrDefaultAsync(x => x.Id == id, ct);

        if (entity == null) return null;

        await SaveProofFilesInternalAsync(entity, proofs, ct);
        entity.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        return MapToDto(entity);
    }

    public async Task<(Stream Stream, string FileName, string ContentType)?> OpenProofAsync(
        long leaveRequestId,
        long proofId,
        CancellationToken ct = default)
    {
        var proof = await _db.LeaveProofs
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.LeaveRequestId == leaveRequestId && p.Id == proofId, ct);

        if (proof == null) return null;

        var stream = await _proofStorage.OpenReadAsync(proof.StoredRelativePath, ct);
        if (stream == null) return null;

        return (stream, proof.FileName, proof.ContentType);
    }

    private async Task SaveProofFilesInternalAsync(
        HrLeaveRequest entity,
        IReadOnlyList<LeaveProofUploadFile> proofs,
        CancellationToken ct)
    {
        foreach (var file in proofs)
        {
            if (file.SizeBytes <= 0) continue;
            var saved = await _proofStorage.SaveAsync(entity.Id, file, ct);
            var proofEntity = new HrLeaveProof
            {
                LeaveRequestId = entity.Id,
                FileName = saved.FileName,
                StoredRelativePath = saved.StoredRelativePath,
                ContentType = saved.ContentType,
                SizeBytes = saved.SizeBytes,
                UploadedAt = DateTime.UtcNow
            };
            entity.Proofs.Add(proofEntity);
            _db.LeaveProofs.Add(proofEntity);
        }
    }

    private async Task ApplyWalletImpactInternalAsync(
        HrLeaveRequest entity,
        string adjType,
        decimal amount,
        string? customRemarks,
        long actorUserId,
        CancellationToken ct)
    {
        if (!entity.SalaryProfileId.HasValue || entity.SalaryProfileId.Value <= 0)
        {
            var resolved = await ResolveStaffIdentityAsync(
                entity.PortalType,
                entity.PortalUserId,
                null,
                entity.StaffName,
                entity.StaffEmail,
                entity.EmployeeCode,
                ct);
            entity.SalaryProfileId = resolved.SalaryProfileId;
            if (string.IsNullOrWhiteSpace(entity.EmployeeCode))
                entity.EmployeeCode = resolved.EmployeeCode;
        }

        if (!entity.SalaryProfileId.HasValue || entity.SalaryProfileId.Value <= 0)
            throw new ArgumentException($"Staff member '{entity.StaffName}' does not have an active salary profile configured in Payroll yet.");

        var leaveLabel = entity.LeaveType == "medical" ? "Medical Leave" : "Non-Medical Leave";
        var durLabel = entity.DurationType switch
        {
            "half_day" => "Half Day (0.5d)",
            "full_day" => "Full Day (1d)",
            _ => $"{entity.TotalDays:0.##} days"
        };
        var desc = $"Leave Request #{entity.Id} — {leaveLabel} ({durLabel}, {entity.StartDate:yyyy-MM-dd})";
        var remarks = string.IsNullOrWhiteSpace(customRemarks) ? entity.Description : customRemarks.Trim();

        var txn = await _accountsClient.RecordWalletAdjustmentAsync(
            entity.SalaryProfileId.Value,
            new WalletAdjustmentRequest(
                AdjustmentType: adjType,
                Amount: amount,
                Description: desc,
                PayrollMonth: entity.StartDate.Month,
                PayrollYear: entity.StartDate.Year,
                Remarks: remarks,
                TransactionDate: DateTime.UtcNow),
            actorUserId,
            ct);

        entity.DeductFromWallet = true;
        entity.WalletAdjustmentType = adjType;
        entity.WalletImpactAmount = amount;
        entity.WalletTransactionId = txn.Id;
        entity.WalletPostedAt = DateTime.UtcNow;
        entity.UpdatedAt = DateTime.UtcNow;
    }

    private async Task<(long? SalaryProfileId, string Name, string Email, string EmployeeCode)> ResolveStaffIdentityAsync(
        string portalType,
        long portalUserId,
        long? explicitProfileId,
        string staffName,
        string staffEmail,
        string? employeeCode,
        CancellationToken ct)
    {
        var profiles = await _accountsClient.GetSalaryProfilesAsync(null, null, ct);
        SalaryProfileResponse? match = null;

        if (explicitProfileId.HasValue && explicitProfileId.Value > 0)
        {
            match = profiles.FirstOrDefault(p => p.Id == explicitProfileId.Value);
        }

        if (match == null && portalUserId > 0)
        {
            match = profiles
                .Where(p => string.Equals(p.PortalType, portalType, StringComparison.OrdinalIgnoreCase) && p.PortalUserId == portalUserId)
                .OrderByDescending(p => string.Equals(p.Status, "Active", StringComparison.OrdinalIgnoreCase))
                .ThenByDescending(p => p.Id)
                .FirstOrDefault();
        }

        if (match == null && !string.IsNullOrWhiteSpace(staffEmail))
        {
            var emailNorm = staffEmail.Trim();
            match = profiles
                .Where(p => string.Equals(p.EmployeeEmail, emailNorm, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(p => string.Equals(p.Status, "Active", StringComparison.OrdinalIgnoreCase))
                .ThenByDescending(p => p.Id)
                .FirstOrDefault();
        }

        return (
            match?.Id ?? explicitProfileId,
            !string.IsNullOrWhiteSpace(staffName) ? staffName.Trim() : (match?.EmployeeName ?? string.Empty),
            !string.IsNullOrWhiteSpace(staffEmail) ? staffEmail.Trim().ToLowerInvariant() : (match?.EmployeeEmail ?? string.Empty),
            !string.IsNullOrWhiteSpace(employeeCode) ? employeeCode.Trim() : (match?.EmployeeCode ?? string.Empty)
        );
    }

    private static string NormalizePortalType(string raw)
    {
        var trimmed = (raw ?? string.Empty).Trim().ToLowerInvariant();
        return trimmed switch
        {
            "account" or "accounts" => "Account",
            "sales" or "sale" => "Sales",
            "operational" or "operations" or "ops" => "Operational",
            "other" => "Other",
            _ => (raw ?? string.Empty).Trim()
        };
    }

    private static string NormalizeLeaveType(string raw)
    {
        var norm = (raw ?? string.Empty).Trim().ToLowerInvariant().Replace("-", "_").Replace(" ", "_");
        return norm switch
        {
            "medical" => "medical",
            "non_medical" or "nonmedical" => "non_medical",
            _ => norm
        };
    }

    private static string NormalizeDuration(string raw)
    {
        var norm = (raw ?? string.Empty).Trim().ToLowerInvariant().Replace("-", "_").Replace(" ", "_");
        return norm switch
        {
            "half_day" or "halfday" or "half" => "half_day",
            "full_day" or "fullday" or "full" => "full_day",
            "custom" => "custom",
            _ => norm
        };
    }

    private static string NormalizeReviewStatus(string raw)
    {
        var norm = (raw ?? string.Empty).Trim().ToLowerInvariant();
        return norm switch
        {
            "approved" or "approve" => "Approved",
            "rejected" or "reject" => "Rejected",
            "cancelled" or "cancel" => "Cancelled",
            _ => (raw ?? string.Empty).Trim()
        };
    }

    private static string NormalizeAdjustmentType(string? raw)
    {
        var norm = (raw ?? "Deduction").Trim().ToLowerInvariant();
        return norm switch
        {
            "deduction" => "Deduction",
            "adjustment" => "Adjustment",
            "extraincentive" or "extra_incentive" => "ExtraIncentive",
            _ => throw new ArgumentException("Invalid WalletAdjustmentType. Allowed: Deduction, Adjustment, ExtraIncentive.")
        };
    }

    private static LeaveRequestResponse MapToDto(HrLeaveRequest e)
        => new(
            e.Id,
            e.PortalType,
            e.PortalUserId,
            e.SalaryProfileId,
            e.StaffName,
            e.StaffEmail,
            e.EmployeeCode,
            e.LeaveType,
            e.DurationType,
            e.HalfDaySession,
            e.StartDate,
            e.EndDate,
            e.TotalDays,
            e.Description,
            e.Status,
            e.DeductFromWallet,
            e.WalletAdjustmentType,
            e.WalletImpactAmount,
            e.WalletTransactionId,
            e.WalletPostedAt,
            e.ReviewedByUserId,
            e.ReviewedByName,
            e.ReviewRemarks,
            e.ReviewedAt,
            e.CreatedByUserId,
            e.CreatedByName,
            e.CreatedAt,
            e.UpdatedAt,
            e.Proofs
                .OrderBy(p => p.Id)
                .Select(p => new LeaveProofDto(p.Id, p.LeaveRequestId, p.FileName, p.ContentType, p.SizeBytes, p.UploadedAt))
                .ToList());
}
