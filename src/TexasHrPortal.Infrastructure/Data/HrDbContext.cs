using Microsoft.EntityFrameworkCore;
using TexasHrPortal.Application.Interfaces;
using TexasHrPortal.Domain.Entities;

namespace TexasHrPortal.Infrastructure.Data;

public class HrDbContext : DbContext, IHrDbContext
{
    public HrDbContext(DbContextOptions<HrDbContext> options) : base(options)
    {
    }

    public DbSet<HrUser> Users => Set<HrUser>();
    public DbSet<HrRefreshToken> RefreshTokens => Set<HrRefreshToken>();
    public DbSet<HrLeaveRequest> LeaveRequests => Set<HrLeaveRequest>();
    public DbSet<HrLeaveProof> LeaveProofs => Set<HrLeaveProof>();
    public DbSet<HrStaffReminder> StaffReminders => Set<HrStaffReminder>();
    public DbSet<HrStaffReminderCompletion> StaffReminderCompletions => Set<HrStaffReminderCompletion>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<HrUser>(entity =>
        {
            entity.ToTable("hr_users");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Email).HasMaxLength(255).IsRequired();
            entity.HasIndex(x => x.Email).IsUnique();
            entity.Property(x => x.PasswordHash).HasMaxLength(500).IsRequired();
            entity.Property(x => x.Role).HasMaxLength(50).IsRequired();
            entity.Property(x => x.LastLoginIp).HasMaxLength(64);
        });

        modelBuilder.Entity<HrRefreshToken>(entity =>
        {
            entity.ToTable("hr_refresh_tokens");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TokenHash).HasMaxLength(128).IsRequired();
            entity.HasIndex(x => x.TokenHash).IsUnique();
            entity.HasIndex(x => x.UserId);
        });

        modelBuilder.Entity<HrLeaveRequest>(entity =>
        {
            entity.ToTable("hr_leave_requests");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.PortalType).HasMaxLength(32).IsRequired();
            entity.Property(x => x.StaffName).HasMaxLength(200).IsRequired();
            entity.Property(x => x.StaffEmail).HasMaxLength(255).IsRequired();
            entity.Property(x => x.EmployeeCode).HasMaxLength(64);
            entity.Property(x => x.LeaveType).HasMaxLength(32).IsRequired();
            entity.Property(x => x.DurationType).HasMaxLength(32).IsRequired();
            entity.Property(x => x.HalfDaySession).HasMaxLength(32);
            entity.Property(x => x.TotalDays).HasPrecision(10, 2);
            entity.Property(x => x.Description).HasMaxLength(2000).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(32).IsRequired();
            entity.Property(x => x.WalletAdjustmentType).HasMaxLength(32);
            entity.Property(x => x.WalletImpactAmount).HasPrecision(18, 3);
            entity.Property(x => x.ReviewedByName).HasMaxLength(200);
            entity.Property(x => x.ReviewRemarks).HasMaxLength(1000);
            entity.Property(x => x.CreatedByName).HasMaxLength(200);
            entity.HasIndex(x => new { x.PortalType, x.PortalUserId });
            entity.HasIndex(x => x.Status);
            entity.HasMany(x => x.Proofs)
                .WithOne(p => p.LeaveRequest)
                .HasForeignKey(p => p.LeaveRequestId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<HrLeaveProof>(entity =>
        {
            entity.ToTable("hr_leave_proofs");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.FileName).HasMaxLength(260).IsRequired();
            entity.Property(x => x.StoredRelativePath).HasMaxLength(500).IsRequired();
            entity.Property(x => x.ContentType).HasMaxLength(120).IsRequired();
            entity.HasIndex(x => x.LeaveRequestId);
        });

        modelBuilder.Entity<HrStaffReminder>(entity =>
        {
            entity.ToTable("hr_staff_reminders");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TargetScope).HasMaxLength(24).IsRequired();
            entity.Property(x => x.PortalType).HasMaxLength(32);
            entity.Property(x => x.StaffName).HasMaxLength(200).IsRequired();
            entity.Property(x => x.StaffEmail).HasMaxLength(255);
            entity.Property(x => x.EmployeeCode).HasMaxLength(64);
            entity.Property(x => x.Title).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Category).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(2000);
            entity.Property(x => x.Frequency).HasMaxLength(32).IsRequired();
            entity.Property(x => x.CreatedByName).HasMaxLength(200);
            entity.HasIndex(x => new { x.TargetScope, x.PortalType, x.PortalUserId });
            entity.HasIndex(x => x.IsActive);
            entity.HasMany(x => x.Completions)
                .WithOne(c => c.Reminder)
                .HasForeignKey(c => c.ReminderId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<HrStaffReminderCompletion>(entity =>
        {
            entity.ToTable("hr_staff_reminder_completions");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.PortalType).HasMaxLength(32).IsRequired();
            entity.Property(x => x.StaffName).HasMaxLength(200).IsRequired();
            entity.Property(x => x.StaffEmail).HasMaxLength(255);
            entity.Property(x => x.CompletedByName).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Notes).HasMaxLength(1000);
            entity.HasIndex(x => new { x.ReminderId, x.PortalType, x.PortalUserId, x.PeriodYear, x.PeriodMonth })
                .IsUnique();
        });

        base.OnModelCreating(modelBuilder);
    }
}
