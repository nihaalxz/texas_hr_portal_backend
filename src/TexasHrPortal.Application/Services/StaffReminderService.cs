using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using TexasHrPortal.Application.Interfaces;
using TexasHrPortal.Contracts.Reminders;
using TexasHrPortal.Domain.Entities;

namespace TexasHrPortal.Application.Services;

public sealed class StaffReminderService : IStaffReminderService
{
    private static readonly HashSet<string> AllowedScopes = new(StringComparer.OrdinalIgnoreCase)
    {
        "Staff", "Portal", "All"
    };

    private static readonly HashSet<string> AllowedPortals = new(StringComparer.OrdinalIgnoreCase)
    {
        "Account", "Sales", "Operational", "Other"
    };

    private static readonly HashSet<string> AllowedFrequencies = new(StringComparer.OrdinalIgnoreCase)
    {
        "Monthly", "Quarterly", "Yearly", "OneTime"
    };

    private readonly IHrDbContext _db;
    private readonly IAccountsPortalClient _accountsClient;

    public StaffReminderService(IHrDbContext db, IAccountsPortalClient accountsClient)
    {
        _db = db;
        _accountsClient = accountsClient;
    }

    public async Task<List<StaffReminderResponse>> GetAllRemindersAsync(
        ReminderFilterQuery query,
        DateTime? asOfUtc = null,
        CancellationToken ct = default)
    {
        var today = (asOfUtc ?? DateTime.UtcNow).Date;

        IQueryable<HrStaffReminder> q = _db.StaffReminders
            .AsNoTracking()
            .Include(x => x.Completions);

        if (!string.IsNullOrWhiteSpace(query.PortalType) && !query.PortalType.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            var portalNorm = NormalizePortalType(query.PortalType);
            q = q.Where(x => x.TargetScope == "All" || (x.PortalType != null && x.PortalType.ToLower() == portalNorm.ToLower()));
        }

        if (!string.IsNullOrWhiteSpace(query.Category) && !query.Category.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            var cat = query.Category.Trim().ToLowerInvariant();
            q = q.Where(x => x.Category.ToLower() == cat);
        }

        if (!string.IsNullOrWhiteSpace(query.Frequency) && !query.Frequency.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            var freq = NormalizeFrequency(query.Frequency).ToLowerInvariant();
            q = q.Where(x => x.Frequency.ToLower() == freq);
        }

        if (query.IsActive.HasValue)
        {
            q = q.Where(x => x.IsActive == query.IsActive.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = query.Search.Trim().ToLowerInvariant();
            q = q.Where(x =>
                x.Title.ToLower().Contains(s) ||
                x.Description.ToLower().Contains(s) ||
                x.StaffName.ToLower().Contains(s) ||
                x.StaffEmail.ToLower().Contains(s) ||
                x.Category.ToLower().Contains(s));
        }

        var list = await q
            .OrderByDescending(x => x.IsActive)
            .ThenBy(x => x.NextDueDate)
            .ThenByDescending(x => x.Id)
            .ToListAsync(ct);

        return list
            .Select(r => MapToDto(r, today, staffPortalType: null, staffPortalUserId: null, staffEmail: null))
            .OrderBy(r => StateSortOrder(r.DueState))
            .ThenBy(r => r.CurrentDueDate)
            .ThenByDescending(r => r.Id)
            .ToList();
    }

    public async Task<List<StaffReminderResponse>> GetRemindersForStaffAsync(
        string portalType,
        long portalUserId,
        string? staffEmail = null,
        DateTime? asOfUtc = null,
        CancellationToken ct = default)
    {
        var today = (asOfUtc ?? DateTime.UtcNow).Date;
        var portalNorm = NormalizePortalType(portalType);
        var emailNorm = (staffEmail ?? string.Empty).Trim().ToLowerInvariant();

        var candidates = await _db.StaffReminders
            .AsNoTracking()
            .Include(x => x.Completions)
            .Where(x => x.IsActive)
            .Where(x =>
                x.TargetScope == "All" ||
                (x.TargetScope == "Portal" && x.PortalType != null && x.PortalType.ToLower() == portalNorm.ToLower()) ||
                (x.TargetScope == "Staff" &&
                 x.PortalType != null &&
                 x.PortalType.ToLower() == portalNorm.ToLower() &&
                 ((portalUserId > 0 && x.PortalUserId == portalUserId) ||
                  (!string.IsNullOrEmpty(emailNorm) && x.StaffEmail.ToLower() == emailNorm))))
            .ToListAsync(ct);

        return candidates
            .Select(r => MapToDto(r, today, portalNorm, portalUserId, emailNorm))
            .OrderBy(r => StateSortOrder(r.DueState))
            .ThenBy(r => r.CurrentDueDate)
            .ThenByDescending(r => r.Id)
            .ToList();
    }

    public async Task<StaffReminderResponse?> GetByIdAsync(long id, DateTime? asOfUtc = null, CancellationToken ct = default)
    {
        var today = (asOfUtc ?? DateTime.UtcNow).Date;
        var entity = await _db.StaffReminders
            .AsNoTracking()
            .Include(x => x.Completions)
            .FirstOrDefaultAsync(x => x.Id == id, ct);

        return entity == null ? null : MapToDto(entity, today, null, null, null);
    }

    public async Task<StaffReminderResponse> CreateAsync(
        CreateStaffReminderInput input,
        long actorUserId,
        string actorName,
        CancellationToken ct = default)
    {
        var resolved = await ValidateAndNormalizeAsync(
            input.TargetScope,
            input.PortalType,
            input.PortalUserId,
            input.StaffName,
            input.StaffEmail,
            input.EmployeeCode,
            input.Title,
            input.Category,
            input.Description,
            input.Frequency,
            input.DueDayOfMonth,
            input.NextDueDate,
            input.RemindDaysBefore,
            ct);

        var now = DateTime.UtcNow;
        var entity = new HrStaffReminder
        {
            TargetScope = resolved.Scope,
            PortalType = resolved.PortalType,
            PortalUserId = resolved.PortalUserId,
            StaffName = resolved.StaffName,
            StaffEmail = resolved.StaffEmail,
            EmployeeCode = resolved.EmployeeCode,
            Title = resolved.Title,
            Category = resolved.Category,
            Description = resolved.Description,
            Frequency = resolved.Frequency,
            DueDayOfMonth = resolved.DueDayOfMonth,
            NextDueDate = resolved.NextDueDate,
            RemindDaysBefore = resolved.RemindDaysBefore,
            IsActive = input.IsActive,
            CreatedByUserId = actorUserId,
            CreatedByName = string.IsNullOrWhiteSpace(actorName) ? "HR Portal" : actorName.Trim(),
            CreatedAt = now,
            UpdatedAt = now
        };

        _db.StaffReminders.Add(entity);
        await _db.SaveChangesAsync(ct);

        return MapToDto(entity, DateTime.UtcNow.Date, null, null, null);
    }

    public async Task<StaffReminderResponse?> UpdateAsync(
        long id,
        UpdateStaffReminderInput input,
        CancellationToken ct = default)
    {
        var entity = await _db.StaffReminders
            .Include(x => x.Completions)
            .FirstOrDefaultAsync(x => x.Id == id, ct);

        if (entity == null) return null;

        var resolved = await ValidateAndNormalizeAsync(
            input.TargetScope,
            input.PortalType,
            input.PortalUserId,
            input.StaffName,
            input.StaffEmail,
            input.EmployeeCode,
            input.Title,
            input.Category,
            input.Description,
            input.Frequency,
            input.DueDayOfMonth,
            input.NextDueDate,
            input.RemindDaysBefore,
            ct);

        entity.TargetScope = resolved.Scope;
        entity.PortalType = resolved.PortalType;
        entity.PortalUserId = resolved.PortalUserId;
        entity.StaffName = resolved.StaffName;
        entity.StaffEmail = resolved.StaffEmail;
        entity.EmployeeCode = resolved.EmployeeCode;
        entity.Title = resolved.Title;
        entity.Category = resolved.Category;
        entity.Description = resolved.Description;
        entity.Frequency = resolved.Frequency;
        entity.DueDayOfMonth = resolved.DueDayOfMonth;
        entity.NextDueDate = resolved.NextDueDate;
        entity.RemindDaysBefore = resolved.RemindDaysBefore;
        entity.IsActive = input.IsActive;
        entity.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);
        return MapToDto(entity, DateTime.UtcNow.Date, null, null, null);
    }

    public async Task<StaffReminderResponse?> SetActiveAsync(long id, bool isActive, CancellationToken ct = default)
    {
        var entity = await _db.StaffReminders
            .Include(x => x.Completions)
            .FirstOrDefaultAsync(x => x.Id == id, ct);

        if (entity == null) return null;

        entity.IsActive = isActive;
        entity.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        return MapToDto(entity, DateTime.UtcNow.Date, null, null, null);
    }

    public async Task<bool> DeleteAsync(long id, CancellationToken ct = default)
    {
        var entity = await _db.StaffReminders.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (entity == null) return false;

        _db.StaffReminders.Remove(entity);
        await _db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<StaffReminderResponse?> MarkCompletedAsync(
        long id,
        CompleteStaffReminderInput input,
        long actorUserId,
        string actorName,
        DateTime? asOfUtc = null,
        CancellationToken ct = default)
    {
        var today = (asOfUtc ?? DateTime.UtcNow).Date;
        var entity = await _db.StaffReminders
            .Include(x => x.Completions)
            .FirstOrDefaultAsync(x => x.Id == id, ct);

        if (entity == null) return null;

        var portalNorm = string.IsNullOrWhiteSpace(input.PortalType)
            ? (entity.PortalType ?? "Other")
            : NormalizePortalType(input.PortalType);

        var (cycleYear, cycleMonth, _) = ResolveCurrentCycle(entity, today);
        var year = input.PeriodYear ?? cycleYear;
        var month = input.PeriodMonth ?? cycleMonth;

        var existing = entity.Completions.FirstOrDefault(c =>
            string.Equals(c.PortalType, portalNorm, StringComparison.OrdinalIgnoreCase) &&
            c.PortalUserId == input.PortalUserId &&
            c.PeriodYear == year &&
            c.PeriodMonth == month);

        var now = DateTime.UtcNow;
        if (existing != null)
        {
            existing.Notes = string.IsNullOrWhiteSpace(input.Notes) ? existing.Notes : input.Notes.Trim();
            existing.CompletedByUserId = actorUserId;
            existing.CompletedByName = string.IsNullOrWhiteSpace(actorName) ? existing.CompletedByName : actorName.Trim();
            existing.CompletedAt = now;
        }
        else
        {
            var completion = new HrStaffReminderCompletion
            {
                ReminderId = entity.Id,
                PortalType = portalNorm,
                PortalUserId = input.PortalUserId,
                StaffName = !string.IsNullOrWhiteSpace(input.StaffName)
                    ? input.StaffName.Trim()
                    : (string.IsNullOrWhiteSpace(entity.StaffName) ? actorName : entity.StaffName),
                StaffEmail = (input.StaffEmail ?? entity.StaffEmail ?? string.Empty).Trim().ToLowerInvariant(),
                PeriodYear = year,
                PeriodMonth = month,
                CompletedByUserId = actorUserId,
                CompletedByName = string.IsNullOrWhiteSpace(actorName) ? "Staff" : actorName.Trim(),
                CompletedAt = now,
                Notes = string.IsNullOrWhiteSpace(input.Notes) ? null : input.Notes.Trim()
            };
            entity.Completions.Add(completion);
            _db.StaffReminderCompletions.Add(completion);
        }

        entity.UpdatedAt = now;
        await _db.SaveChangesAsync(ct);

        return MapToDto(entity, today, portalNorm, input.PortalUserId, input.StaffEmail?.Trim().ToLowerInvariant());
    }

    public async Task<StaffReminderResponse?> ReopenAsync(
        long id,
        ReopenStaffReminderInput input,
        DateTime? asOfUtc = null,
        CancellationToken ct = default)
    {
        var today = (asOfUtc ?? DateTime.UtcNow).Date;
        var entity = await _db.StaffReminders
            .Include(x => x.Completions)
            .FirstOrDefaultAsync(x => x.Id == id, ct);

        if (entity == null) return null;

        var portalNorm = string.IsNullOrWhiteSpace(input.PortalType)
            ? (entity.PortalType ?? "Other")
            : NormalizePortalType(input.PortalType);

        var (cycleYear, cycleMonth, _) = ResolveCurrentCycle(entity, today);
        var year = input.PeriodYear ?? cycleYear;
        var month = input.PeriodMonth ?? cycleMonth;

        var existing = entity.Completions.FirstOrDefault(c =>
            string.Equals(c.PortalType, portalNorm, StringComparison.OrdinalIgnoreCase) &&
            c.PortalUserId == input.PortalUserId &&
            c.PeriodYear == year &&
            c.PeriodMonth == month);

        if (existing != null)
        {
            entity.Completions.Remove(existing);
            _db.StaffReminderCompletions.Remove(existing);
            entity.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
        }

        return MapToDto(entity, today, portalNorm, input.PortalUserId, null);
    }

    private async Task<(
        string Scope,
        string? PortalType,
        long? PortalUserId,
        string StaffName,
        string StaffEmail,
        string EmployeeCode,
        string Title,
        string Category,
        string Description,
        string Frequency,
        int? DueDayOfMonth,
        DateTime NextDueDate,
        int RemindDaysBefore)> ValidateAndNormalizeAsync(
        string rawScope,
        string? rawPortalType,
        long? rawPortalUserId,
        string? rawStaffName,
        string? rawStaffEmail,
        string? rawEmployeeCode,
        string rawTitle,
        string rawCategory,
        string? rawDescription,
        string rawFrequency,
        int? rawDueDayOfMonth,
        DateTime rawNextDueDate,
        int rawRemindDaysBefore,
        CancellationToken ct)
    {
        var scope = NormalizeScope(rawScope);
        if (!AllowedScopes.Contains(scope))
            throw new ArgumentException("Invalid TargetScope. Allowed: Staff, Portal, All.");

        if (string.IsNullOrWhiteSpace(rawTitle))
            throw new ArgumentException("Reminder title is required.");

        var freq = NormalizeFrequency(rawFrequency);
        if (!AllowedFrequencies.Contains(freq))
            throw new ArgumentException("Invalid Frequency. Allowed: Monthly, Quarterly, Yearly, OneTime.");

        var dueDate = (rawNextDueDate == default ? DateTime.UtcNow : rawNextDueDate).Date;
        dueDate = DateTime.SpecifyKind(dueDate, DateTimeKind.Utc);

        int? dueDay = freq == "OneTime"
            ? null
            : Math.Clamp(rawDueDayOfMonth ?? dueDate.Day, 1, 31);

        var remindDays = Math.Clamp(rawRemindDaysBefore, 0, 60);
        var category = NormalizeCategory(rawCategory);
        var title = rawTitle.Trim();
        var description = (rawDescription ?? string.Empty).Trim();

        string? portalType = null;
        long? portalUserId = null;
        string staffName;
        string staffEmail = string.Empty;
        string employeeCode = string.Empty;

        if (scope == "All")
        {
            staffName = "All Staff";
        }
        else if (scope == "Portal")
        {
            if (string.IsNullOrWhiteSpace(rawPortalType))
                throw new ArgumentException("PortalType is required when targeting a portal.");

            portalType = NormalizePortalType(rawPortalType);
            if (!AllowedPortals.Contains(portalType))
                throw new ArgumentException("Invalid PortalType. Allowed: Account, Sales, Operational, Other.");

            staffName = $"All {PortalDisplayLabel(portalType)} Staff";
        }
        else
        {
            if (string.IsNullOrWhiteSpace(rawPortalType))
                throw new ArgumentException("PortalType is required when targeting a staff member.");

            portalType = NormalizePortalType(rawPortalType);
            if (!AllowedPortals.Contains(portalType))
                throw new ArgumentException("Invalid PortalType. Allowed: Account, Sales, Operational, Other.");

            portalUserId = rawPortalUserId.HasValue && rawPortalUserId.Value > 0 ? rawPortalUserId.Value : null;
            staffName = (rawStaffName ?? string.Empty).Trim();
            staffEmail = (rawStaffEmail ?? string.Empty).Trim().ToLowerInvariant();
            employeeCode = (rawEmployeeCode ?? string.Empty).Trim();

            if (string.IsNullOrWhiteSpace(staffName) && portalUserId.HasValue)
            {
                var directory = await _accountsClient.GetStaffDirectoryAsync(ct);
                var match = directory.FirstOrDefault(d =>
                    string.Equals(d.PortalType, portalType, StringComparison.OrdinalIgnoreCase) &&
                    d.PortalUserId == portalUserId.Value);
                if (match != null)
                {
                    staffName = match.Name;
                    staffEmail = string.IsNullOrWhiteSpace(staffEmail) ? match.Email.Trim().ToLowerInvariant() : staffEmail;
                }
            }

            if (string.IsNullOrWhiteSpace(staffName))
                throw new ArgumentException("Staff member name is required.");
        }

        return (
            scope,
            portalType,
            portalUserId,
            staffName,
            staffEmail,
            employeeCode,
            title,
            category,
            description,
            freq,
            dueDay,
            dueDate,
            remindDays);
    }

    public static (int Year, int Month, DateTime DueDate) ResolveCurrentCycle(HrStaffReminder reminder, DateTime todayUtc)
    {
        var anchor = reminder.NextDueDate.Date;
        var today = todayUtc.Date;

        if (string.Equals(reminder.Frequency, "OneTime", StringComparison.OrdinalIgnoreCase))
        {
            return (anchor.Year, anchor.Month, DateTime.SpecifyKind(anchor, DateTimeKind.Utc));
        }

        var stepMonths = reminder.Frequency switch
        {
            "Quarterly" => 3,
            "Yearly" => 12,
            _ => 1
        };

        var targetDay = reminder.DueDayOfMonth ?? anchor.Day;
        var currentMonthStart = new DateTime(today.Year, today.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var cycleStart = new DateTime(anchor.Year, anchor.Month, 1, 0, 0, 0, DateTimeKind.Utc);

        while (cycleStart < currentMonthStart)
        {
            cycleStart = cycleStart.AddMonths(stepMonths);
        }

        var clampedDay = Math.Clamp(targetDay, 1, DateTime.DaysInMonth(cycleStart.Year, cycleStart.Month));
        var dueDate = new DateTime(cycleStart.Year, cycleStart.Month, clampedDay, 0, 0, 0, DateTimeKind.Utc);
        return (cycleStart.Year, cycleStart.Month, dueDate);
    }

    private static StaffReminderResponse MapToDto(
        HrStaffReminder entity,
        DateTime todayUtc,
        string? staffPortalType,
        long? staffPortalUserId,
        string? staffEmail)
    {
        var (cycleYear, cycleMonth, currentDueDate) = ResolveCurrentCycle(entity, todayUtc);

        var cycleCompletions = entity.Completions
            .Where(c => c.PeriodYear == cycleYear && c.PeriodMonth == cycleMonth)
            .OrderByDescending(c => c.CompletedAt)
            .Select(c => new StaffReminderCompletionDto(
                c.Id,
                c.ReminderId,
                c.PortalType,
                c.PortalUserId,
                c.StaffName,
                c.PeriodYear,
                c.PeriodMonth,
                c.CompletedByUserId,
                c.CompletedByName,
                c.CompletedAt,
                c.Notes))
            .ToList();

        StaffReminderCompletionDto? myCompletion = null;
        if (!string.IsNullOrWhiteSpace(staffPortalType))
        {
            myCompletion = cycleCompletions.FirstOrDefault(c =>
                string.Equals(c.PortalType, staffPortalType, StringComparison.OrdinalIgnoreCase) &&
                (!staffPortalUserId.HasValue || staffPortalUserId.Value <= 0 || c.PortalUserId == staffPortalUserId.Value));
        }
        else
        {
            myCompletion = cycleCompletions.FirstOrDefault();
        }

        var isCompletedForCycle = myCompletion != null;
        string dueState;
        if (!entity.IsActive)
        {
            dueState = "Paused";
        }
        else if (isCompletedForCycle)
        {
            dueState = "Completed";
        }
        else
        {
            var daysUntilDue = (currentDueDate.Date - todayUtc.Date).Days;
            if (daysUntilDue < 0) dueState = "Overdue";
            else if (daysUntilDue == 0) dueState = "DueToday";
            else if (daysUntilDue <= Math.Max(0, entity.RemindDaysBefore)) dueState = "DueSoon";
            else dueState = "Upcoming";
        }

        return new StaffReminderResponse(
            entity.Id,
            entity.TargetScope,
            entity.PortalType,
            entity.PortalUserId,
            entity.StaffName,
            entity.StaffEmail,
            entity.EmployeeCode,
            entity.Title,
            entity.Category,
            entity.Description,
            entity.Frequency,
            entity.DueDayOfMonth,
            entity.NextDueDate,
            entity.RemindDaysBefore,
            entity.IsActive,
            cycleYear,
            cycleMonth,
            currentDueDate,
            dueState,
            isCompletedForCycle,
            cycleCompletions.Count,
            myCompletion,
            cycleCompletions,
            entity.CreatedByUserId,
            entity.CreatedByName,
            entity.CreatedAt,
            entity.UpdatedAt);
    }

    private static int StateSortOrder(string dueState) => dueState switch
    {
        "Overdue" => 0,
        "DueToday" => 1,
        "DueSoon" => 2,
        "Upcoming" => 3,
        "Completed" => 4,
        "Paused" => 5,
        _ => 6
    };

    private static string NormalizeScope(string? raw)
    {
        var norm = (raw ?? string.Empty).Trim().ToLowerInvariant();
        return norm switch
        {
            "staff" or "individual" or "user" => "Staff",
            "portal" or "team" => "Portal",
            "all" or "everyone" => "All",
            _ => (raw ?? string.Empty).Trim()
        };
    }

    private static string NormalizePortalType(string? raw)
    {
        var norm = (raw ?? string.Empty).Trim().ToLowerInvariant();
        return norm switch
        {
            "account" or "accounts" => "Account",
            "sales" or "sale" => "Sales",
            "operational" or "operations" or "ops" => "Operational",
            "other" => "Other",
            _ => (raw ?? string.Empty).Trim()
        };
    }

    private static string PortalDisplayLabel(string portalType) => portalType switch
    {
        "Account" => "Accounts",
        "Operational" => "Operations",
        _ => portalType
    };

    private static string NormalizeFrequency(string? raw)
    {
        var norm = (raw ?? string.Empty).Trim().ToLowerInvariant().Replace("-", "").Replace("_", "").Replace(" ", "");
        return norm switch
        {
            "monthly" => "Monthly",
            "quarterly" => "Quarterly",
            "yearly" or "annual" or "annually" => "Yearly",
            "onetime" or "once" => "OneTime",
            _ => (raw ?? string.Empty).Trim()
        };
    }

    private static string NormalizeCategory(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "Other";
        var trimmed = raw.Trim();
        return trimmed.ToLowerInvariant() switch
        {
            "sim" or "sim recharge" or "sim_recharge" => "SIM Recharge",
            "gosi" or "gosi payment" or "gosi payments" or "gosi_payment" => "GOSI Payment",
            "visa" or "visa renewal" or "visa_renewal" => "Visa Renewal",
            "document" or "document renewal" or "doc renewal" => "Document Renewal",
            "other" => "Other",
            _ => trimmed
        };
    }
}
