using System;
using System.Collections.Generic;

namespace TexasHrPortal.Contracts.Reminders;

public record StaffReminderCompletionDto(
    long Id,
    long ReminderId,
    string PortalType,
    long PortalUserId,
    string StaffName,
    int PeriodYear,
    int PeriodMonth,
    long CompletedByUserId,
    string CompletedByName,
    DateTime CompletedAt,
    string? Notes
);

public record StaffReminderResponse(
    long Id,
    string TargetScope,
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
    int RemindDaysBefore,
    bool IsActive,
    int CurrentCycleYear,
    int CurrentCycleMonth,
    DateTime CurrentDueDate,
    string DueState,
    bool IsCompletedForCycle,
    int CompletionCountForCycle,
    StaffReminderCompletionDto? MyCompletion,
    List<StaffReminderCompletionDto> Completions,
    long CreatedByUserId,
    string CreatedByName,
    DateTime CreatedAt,
    DateTime UpdatedAt
);

public record CreateStaffReminderInput(
    string TargetScope,
    string? PortalType,
    long? PortalUserId,
    string? StaffName,
    string? StaffEmail,
    string? EmployeeCode,
    string Title,
    string Category,
    string? Description,
    string Frequency,
    int? DueDayOfMonth,
    DateTime NextDueDate,
    int RemindDaysBefore = 3,
    bool IsActive = true
);

public record UpdateStaffReminderInput(
    string TargetScope,
    string? PortalType,
    long? PortalUserId,
    string? StaffName,
    string? StaffEmail,
    string? EmployeeCode,
    string Title,
    string Category,
    string? Description,
    string Frequency,
    int? DueDayOfMonth,
    DateTime NextDueDate,
    int RemindDaysBefore = 3,
    bool IsActive = true
);

public record CompleteStaffReminderInput(
    string PortalType,
    long PortalUserId,
    string? StaffName = null,
    string? StaffEmail = null,
    string? Notes = null,
    int? PeriodYear = null,
    int? PeriodMonth = null
);

public record ReopenStaffReminderInput(
    string PortalType,
    long PortalUserId,
    int? PeriodYear = null,
    int? PeriodMonth = null
);
