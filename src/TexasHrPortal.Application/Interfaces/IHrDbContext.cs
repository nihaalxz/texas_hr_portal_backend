using Microsoft.EntityFrameworkCore;
using TexasHrPortal.Domain.Entities;

namespace TexasHrPortal.Application.Interfaces;

public interface IHrDbContext
{
    DbSet<HrUser> Users { get; }
    DbSet<HrRefreshToken> RefreshTokens { get; }
    DbSet<HrLeaveRequest> LeaveRequests { get; }
    DbSet<HrLeaveProof> LeaveProofs { get; }
    DbSet<HrStaffReminder> StaffReminders { get; }
    DbSet<HrStaffReminderCompletion> StaffReminderCompletions { get; }
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}
