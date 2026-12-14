using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TexasHrPortal.Contracts.Reminders;

namespace TexasHrPortal.Application.Services;

public record ReminderFilterQuery(
    string? PortalType = null,
    string? Category = null,
    string? Frequency = null,
    bool? IsActive = null,
    string? Search = null
);

public interface IStaffReminderService
{
    Task<List<StaffReminderResponse>> GetAllRemindersAsync(
        ReminderFilterQuery query,
        DateTime? asOfUtc = null,
        CancellationToken ct = default);

    Task<List<StaffReminderResponse>> GetRemindersForStaffAsync(
        string portalType,
        long portalUserId,
        string? staffEmail = null,
        DateTime? asOfUtc = null,
        CancellationToken ct = default);

    Task<StaffReminderResponse?> GetByIdAsync(long id, DateTime? asOfUtc = null, CancellationToken ct = default);

    Task<StaffReminderResponse> CreateAsync(
        CreateStaffReminderInput input,
        long actorUserId,
        string actorName,
        CancellationToken ct = default);

    Task<StaffReminderResponse?> UpdateAsync(
        long id,
        UpdateStaffReminderInput input,
        CancellationToken ct = default);

    Task<StaffReminderResponse?> SetActiveAsync(long id, bool isActive, CancellationToken ct = default);

    Task<bool> DeleteAsync(long id, CancellationToken ct = default);

    Task<StaffReminderResponse?> MarkCompletedAsync(
        long id,
        CompleteStaffReminderInput input,
        long actorUserId,
        string actorName,
        DateTime? asOfUtc = null,
        CancellationToken ct = default);

    Task<StaffReminderResponse?> ReopenAsync(
        long id,
        ReopenStaffReminderInput input,
        DateTime? asOfUtc = null,
        CancellationToken ct = default);
}
