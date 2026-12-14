using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TexasHrPortal.Api.Controllers;
using TexasHrPortal.Application.Interfaces;
using TexasHrPortal.Application.Services;
using TexasHrPortal.Contracts.Payroll;
using TexasHrPortal.Contracts.Reminders;
using TexasHrPortal.Infrastructure.Data;
using TexasHrPortal.Infrastructure.Options;

namespace TexasHrPortal.UnitTests;

public sealed class StaffReminderServiceTests
{
    private sealed class StubAccountsClientForReminders : IAccountsPortalClient
    {
        public List<StaffUserLookupResponse> Directory { get; set; } = new();

        public Task<List<StaffUserLookupResponse>> GetStaffDirectoryAsync(CancellationToken ct = default)
            => Task.FromResult(Directory);

        public Task<List<SalaryProfileResponse>> GetSalaryProfilesAsync(string? portalType = null, string? status = null, CancellationToken ct = default) => Task.FromResult(new List<SalaryProfileResponse>());
        public Task<SalaryProfileResponse?> GetSalaryProfileByIdAsync(long id, CancellationToken ct = default) => Task.FromResult<SalaryProfileResponse?>(null);
        public Task<SalaryProfileResponse> CreateSalaryProfileAsync(CreateSalaryProfileRequest request, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<SalaryProfileResponse> UpdateSalaryProfileAsync(long id, UpdateSalaryProfileRequest request, long actorUserId, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<SalaryProfileResponse> UpdateSalaryProfileStatusAsync(long id, UpdateSalaryProfileStatusRequest request, long actorUserId, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<List<SalaryRevisionResponse>> GetSalaryRevisionsAsync(long profileId, CancellationToken ct = default) => Task.FromResult(new List<SalaryRevisionResponse>());
        public Task<StaffWalletsDashboardResponse> GetStaffWalletsAsync(string? portalType = null, string? status = "Active", CancellationToken ct = default) => throw new NotImplementedException();
        public Task<StaffWalletStatementResponse?> GetStaffWalletStatementAsync(long profileId, int? month = null, int? year = null, string? type = null, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<StaffWalletTransactionResponse> RecordWalletAdjustmentAsync(long profileId, WalletAdjustmentRequest request, long actorUserId, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<List<MonthlyAccrualPreviewItemResponse>> PreviewMonthlyAccrualAsync(int month, int year, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<RunMonthlyAccrualResponse> RunMonthlyAccrualAsync(RunMonthlyAccrualRequest request, long actorUserId, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<List<SalaryPaymentResponse>> GetSalaryPaymentsAsync(string? status = null, int? month = null, int? year = null, string? portalType = null, CancellationToken ct = default) => Task.FromResult(new List<SalaryPaymentResponse>());
        public Task<SalaryPaymentResponse?> GetSalaryPaymentByIdAsync(long id, CancellationToken ct = default) => Task.FromResult<SalaryPaymentResponse?>(null);
        public Task<SalaryPaymentResponse> CreateSalaryPaymentAsync(CreateSalaryPaymentRequest request, long actorUserId, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<SalaryPaymentResponse> UpdateSalaryPaymentStatusAsync(long id, UpdateSalaryPaymentStatusRequest request, long actorUserId, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<PaymentSourcesResponse> GetPaymentSourcesAsync(CancellationToken ct = default) => throw new NotImplementedException();
        public Task<byte[]?> GetSalarySlipPdfAsync(long paymentId, CancellationToken ct = default) => Task.FromResult<byte[]?>(null);
        public Task<byte[]?> GetWalletStatementPdfAsync(long profileId, int? month = null, int? year = null, string? type = null, CancellationToken ct = default) => Task.FromResult<byte[]?>(null);
        public Task<JsonElement> GetSalesmenReportAsync(string? startDate = null, string? endDate = null, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<JsonElement> GetSalesmanProfitRecordsAsync(long salesmanId, string? startDate = null, string? endDate = null, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<JsonElement> GetSalesmanProfitAdjustmentsAsync(long? salesmanId = null, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<JsonElement> GetSalesEntriesByTypeAsync(string serviceType, int page = 1, int pageSize = 500, string? startDate = null, string? endDate = null, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<byte[]?> GetSalesmenSummaryPdfAsync(string? startDate = null, string? endDate = null, CancellationToken ct = default) => Task.FromResult<byte[]?>(null);
        public Task<byte[]?> GetSalesmanDetailPdfAsync(long salesmanId, string? salesmanName = null, string? startDate = null, string? endDate = null, CancellationToken ct = default) => Task.FromResult<byte[]?>(null);
    }

    private static HrDbContext CreateDb(string name)
        => new(new DbContextOptionsBuilder<HrDbContext>().UseInMemoryDatabase(name).Options);

    [Fact]
    public async Task CreateMonthlyReminder_ScopesTargetsAndTracksCycleCompletion()
    {
        await using var db = CreateDb(nameof(CreateMonthlyReminder_ScopesTargetsAndTracksCycleCompletion));
        var service = new StaffReminderService(db, new StubAccountsClientForReminders());

        var sim = await service.CreateAsync(
            new CreateStaffReminderInput(
                TargetScope: "Portal",
                PortalType: "Sales",
                PortalUserId: null,
                StaffName: null,
                StaffEmail: null,
                EmployeeCode: null,
                Title: "Monthly SIM Recharge",
                Category: "SIM Recharge",
                Description: "Top up company SIM before the 15th",
                Frequency: "Monthly",
                DueDayOfMonth: 15,
                NextDueDate: new DateTime(2026, 12, 15, 0, 0, 0, DateTimeKind.Utc),
                RemindDaysBefore: 3),
            actorUserId: 1,
            actorName: "HR Admin");

        var gosi = await service.CreateAsync(
            new CreateStaffReminderInput(
                TargetScope: "Staff",
                PortalType: "Account",
                PortalUserId: 9,
                StaffName: "Fatima Acc",
                StaffEmail: "fatima@texastravels.com",
                EmployeeCode: "ACC-9",
                Title: "GOSI Monthly Payment",
                Category: "GOSI Payment",
                Description: "Submit monthly GOSI contribution",
                Frequency: "Monthly",
                DueDayOfMonth: 10,
                NextDueDate: new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc),
                RemindDaysBefore: 3),
            actorUserId: 1,
            actorName: "HR Admin");

        var visaAll = await service.CreateAsync(
            new CreateStaffReminderInput(
                TargetScope: "All",
                PortalType: null,
                PortalUserId: null,
                StaffName: null,
                StaffEmail: null,
                EmployeeCode: null,
                Title: "Passport & Visa Check",
                Category: "Visa Renewal",
                Description: "Verify upcoming expiry dates",
                Frequency: "Monthly",
                DueDayOfMonth: 28,
                NextDueDate: new DateTime(2026, 12, 28, 0, 0, 0, DateTimeKind.Utc),
                RemindDaysBefore: 3),
            actorUserId: 1,
            actorName: "HR Admin");

        var asOf = new DateTime(2026, 12, 14, 0, 0, 0, DateTimeKind.Utc);
        var salesReminders = await service.GetRemindersForStaffAsync("Sales", 2, "ali@texastravels.com", asOf);
        Assert.Equal(2, salesReminders.Count);
        Assert.Contains(salesReminders, r => r.Id == sim.Id && r.DueState == "DueSoon");
        Assert.Contains(salesReminders, r => r.Id == visaAll.Id && r.DueState == "Upcoming");
        Assert.DoesNotContain(salesReminders, r => r.Id == gosi.Id);

        var accReminders = await service.GetRemindersForStaffAsync("Account", 9, "fatima@texastravels.com", asOf);
        Assert.Contains(accReminders, r => r.Id == gosi.Id && r.DueState == "Overdue");

        // Mark SIM recharge done in Dec 2026 for Sales user #2
        var completed = await service.MarkCompletedAsync(
            sim.Id,
            new CompleteStaffReminderInput("Sales", 2, "Ali Sales", "ali@texastravels.com", "Recharged BHD 5"),
            actorUserId: 2,
            actorName: "Ali Sales",
            asOfUtc: asOf);

        Assert.NotNull(completed);
        Assert.True(completed!.IsCompletedForCycle);
        Assert.Equal("Completed", completed.DueState);

        // Next month (Jan 2027) resets to Upcoming/DueSoon automatically
        var janReminders = await service.GetRemindersForStaffAsync("Sales", 2, "ali@texastravels.com", new DateTime(2027, 1, 13, 0, 0, 0, DateTimeKind.Utc));
        var janSim = janReminders.Single(r => r.Id == sim.Id);
        Assert.False(janSim.IsCompletedForCycle);
        Assert.Equal("DueSoon", janSim.DueState);
        Assert.Equal(2027, janSim.CurrentCycleYear);
        Assert.Equal(1, janSim.CurrentCycleMonth);

        // Reopen in Dec 2026
        var reopened = await service.ReopenAsync(sim.Id, new ReopenStaffReminderInput("Sales", 2), asOf);
        Assert.NotNull(reopened);
        Assert.False(reopened!.IsCompletedForCycle);
        Assert.Equal("DueSoon", reopened.DueState);
    }

    [Fact]
    public void ReminderController_EnforcesHrPolicies()
    {
        var hrCtrlType = typeof(HrStaffRemindersController);
        Assert.Equal("RequireHrReader", hrCtrlType.GetCustomAttribute<AuthorizeAttribute>()?.Policy);
        Assert.Equal("RequireHrWriter", hrCtrlType.GetMethod(nameof(HrStaffRemindersController.Create))?.GetCustomAttribute<AuthorizeAttribute>()?.Policy);
        Assert.Equal("RequireHrWriter", hrCtrlType.GetMethod(nameof(HrStaffRemindersController.Delete))?.GetCustomAttribute<AuthorizeAttribute>()?.Policy);
    }
}
