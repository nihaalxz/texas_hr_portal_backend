using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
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
using TexasHrPortal.Contracts.Leave;
using TexasHrPortal.Contracts.Payroll;
using TexasHrPortal.Infrastructure.Data;
using TexasHrPortal.Infrastructure.Options;

namespace TexasHrPortal.UnitTests;

public sealed class LeaveRequestServiceTests
{
    private sealed class StubAccountsClientForLeave : IAccountsPortalClient
    {
        public List<SalaryProfileResponse> Profiles { get; set; } = new();
        public List<(long ProfileId, WalletAdjustmentRequest Request, long ActorUserId)> RecordedAdjustments { get; } = new();
        private long _nextTxnId = 500;

        public Task<List<SalaryProfileResponse>> GetSalaryProfilesAsync(string? portalType = null, string? status = null, CancellationToken ct = default)
            => Task.FromResult(Profiles);

        public Task<StaffWalletTransactionResponse> RecordWalletAdjustmentAsync(long profileId, WalletAdjustmentRequest request, long actorUserId, CancellationToken ct = default)
        {
            RecordedAdjustments.Add((profileId, request, actorUserId));
            var txnId = ++_nextTxnId;
            return Task.FromResult(new StaffWalletTransactionResponse(
                txnId, profileId, request.AdjustmentType, request.Amount, -300m, -300m + request.Amount,
                request.PayrollMonth, request.PayrollYear, null, null, request.Description, request.Remarks, actorUserId, DateTime.UtcNow));
        }

        public Task<List<StaffUserLookupResponse>> GetStaffDirectoryAsync(CancellationToken ct = default) => Task.FromResult(new List<StaffUserLookupResponse>());
        public Task<SalaryProfileResponse?> GetSalaryProfileByIdAsync(long id, CancellationToken ct = default) => Task.FromResult(Profiles.FirstOrDefault(p => p.Id == id));
        public Task<SalaryProfileResponse> CreateSalaryProfileAsync(CreateSalaryProfileRequest request, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<SalaryProfileResponse> UpdateSalaryProfileAsync(long id, UpdateSalaryProfileRequest request, long actorUserId, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<SalaryProfileResponse> UpdateSalaryProfileStatusAsync(long id, UpdateSalaryProfileStatusRequest request, long actorUserId, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<List<SalaryRevisionResponse>> GetSalaryRevisionsAsync(long profileId, CancellationToken ct = default) => Task.FromResult(new List<SalaryRevisionResponse>());
        public Task<StaffWalletsDashboardResponse> GetStaffWalletsAsync(string? portalType = null, string? status = "Active", CancellationToken ct = default) => throw new NotImplementedException();
        public Task<StaffWalletStatementResponse?> GetStaffWalletStatementAsync(long profileId, int? month = null, int? year = null, string? type = null, CancellationToken ct = default) => throw new NotImplementedException();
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

    private sealed class InMemoryProofStorage : ILeaveProofStorage
    {
        public Dictionary<string, byte[]> Files { get; } = new();

        public async Task<SavedLeaveProofFile> SaveAsync(long leaveRequestId, LeaveProofUploadFile file, CancellationToken ct = default)
        {
            using var ms = new MemoryStream();
            await file.Content.CopyToAsync(ms, ct);
            var key = $"{leaveRequestId}/{file.FileName}";
            Files[key] = ms.ToArray();
            return new SavedLeaveProofFile(file.FileName, key, file.ContentType, ms.Length);
        }

        public Task<Stream?> OpenReadAsync(string storedRelativePath, CancellationToken ct = default)
            => Task.FromResult<Stream?>(Files.TryGetValue(storedRelativePath, out var bytes) ? new MemoryStream(bytes) : null);

        public Task DeleteIfExistsAsync(string storedRelativePath, CancellationToken ct = default)
        {
            Files.Remove(storedRelativePath);
            return Task.CompletedTask;
        }
    }

    private static HrDbContext CreateDb(string name)
        => new(new DbContextOptionsBuilder<HrDbContext>().UseInMemoryDatabase(name).Options);

    [Fact]
    public async Task CreateAndApproveWithWalletDeduction_ResolvesProfileSavesProofAndPreventsDuplicatePost()
    {
        await using var db = CreateDb(nameof(CreateAndApproveWithWalletDeduction_ResolvesProfileSavesProofAndPreventsDuplicatePost));
        var now = DateTime.UtcNow;
        var accountsStub = new StubAccountsClientForLeave
        {
            Profiles =
            [
                new SalaryProfileResponse(7, "Sales", 12, "Ali Hassan", "ali@texastravels.com", "EMP-S12", 300m, 50m, "BHD", now, null, "Active", null, now, null, -300m)
            ]
        };
        var storage = new InMemoryProofStorage();
        var service = new LeaveRequestService(db, accountsStub, storage);

        var pdfStream = new MemoryStream(Encoding.UTF8.GetBytes("%PDF-1.4 fake medical report"));
        var proofUpload = new LeaveProofUploadFile("medical_report.pdf", "application/pdf", pdfStream.Length, pdfStream);

        var created = await service.CreateLeaveRequestAsync(
            new CreateLeaveCommand(
                PortalType: "Sales",
                PortalUserId: 12,
                SalaryProfileId: null,
                StaffName: "Ali Hassan",
                StaffEmail: "ali@texastravels.com",
                EmployeeCode: null,
                LeaveType: "medical",
                DurationType: "half_day",
                HalfDaySession: "morning",
                StartDate: new DateTime(2026, 12, 15),
                EndDate: null,
                TotalDays: null,
                Description: "Dental clinic visit",
                CreatedByUserId: 12,
                CreatedByName: "Ali Hassan"),
            [proofUpload]);

        Assert.Equal("Pending", created.Status);
        Assert.Equal(7, created.SalaryProfileId);
        Assert.Equal("EMP-S12", created.EmployeeCode);
        Assert.Equal(0.5m, created.TotalDays);
        Assert.Equal("morning", created.HalfDaySession);
        Assert.Single(created.Proofs);
        Assert.Equal("medical_report.pdf", created.Proofs[0].FileName);

        var reviewed = await service.ReviewLeaveRequestAsync(
            created.Id,
            new ReviewLeaveRequestInput("Approved", "Approved half day", DeductFromWallet: true, WalletAdjustmentType: "Deduction", WalletImpactAmount: 5.000m),
            reviewerUserId: 1,
            reviewerName: "HR Admin");

        Assert.NotNull(reviewed);
        Assert.Equal("Approved", reviewed!.Status);
        Assert.Equal(5.000m, reviewed.WalletImpactAmount);
        Assert.NotNull(reviewed.WalletTransactionId);
        Assert.Single(accountsStub.RecordedAdjustments);
        Assert.Equal(7, accountsStub.RecordedAdjustments[0].ProfileId);
        Assert.Equal("Deduction", accountsStub.RecordedAdjustments[0].Request.AdjustmentType);

        // Attempt second wallet post -> blocked
        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.PostWalletImpactAsync(created.Id, new PostLeaveWalletImpactInput("Deduction", 5m), 1));
    }

    [Fact]
    public async Task CustomDuration_ComputesDaysAndAllowsStaffCancelOnlyWhilePending()
    {
        await using var db = CreateDb(nameof(CustomDuration_ComputesDaysAndAllowsStaffCancelOnlyWhilePending));
        var accountsStub = new StubAccountsClientForLeave();
        var service = new LeaveRequestService(db, accountsStub, new InMemoryProofStorage());

        var created = await service.CreateLeaveRequestAsync(
            new CreateLeaveCommand(
                PortalType: "Operational",
                PortalUserId: 5,
                SalaryProfileId: null,
                StaffName: "Omar Ops",
                StaffEmail: "omar@texastravels.com",
                EmployeeCode: null,
                LeaveType: "non_medical",
                DurationType: "custom",
                HalfDaySession: null,
                StartDate: new DateTime(2026, 12, 20),
                EndDate: new DateTime(2026, 12, 22),
                TotalDays: null,
                Description: "Family travel",
                CreatedByUserId: 5,
                CreatedByName: "Omar Ops"),
            null);

        Assert.Equal(3m, created.TotalDays);

        // Wrong staff cannot cancel
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.CancelByStaffAsync(created.Id, new CancelLeaveRequestInput("Operational", 99, "other@texastravels.com")));

        var cancelled = await service.CancelByStaffAsync(created.Id, new CancelLeaveRequestInput("Operational", 5, "omar@texastravels.com"));
        Assert.NotNull(cancelled);
        Assert.Equal("Cancelled", cancelled!.Status);
    }

    [Fact]
    public async Task InternalAndHrControllers_EnforceSyncKeyAndHrPolicies()
    {
        await using var db = CreateDb(nameof(InternalAndHrControllers_EnforceSyncKeyAndHrPolicies));
        var service = new LeaveRequestService(db, new StubAccountsClientForLeave(), new InMemoryProofStorage());

        var internalCtrl = new InternalLeaveController(service, Options.Create(new SyncOptions { ApiKey = "secret-key" }))
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        var unauth = await internalCtrl.GetForStaff("Sales", 1);
        Assert.IsType<UnauthorizedObjectResult>(unauth.Result);

        var hrCtrlType = typeof(HrLeaveRequestsController);
        var clsAuth = hrCtrlType.GetCustomAttribute<AuthorizeAttribute>();
        Assert.Equal("RequireHrReader", clsAuth?.Policy);
        Assert.Equal("RequireHrWriter", hrCtrlType.GetMethod(nameof(HrLeaveRequestsController.Review))?.GetCustomAttribute<AuthorizeAttribute>()?.Policy);
        Assert.Equal("RequireHrWriter", hrCtrlType.GetMethod(nameof(HrLeaveRequestsController.PostWalletImpact))?.GetCustomAttribute<AuthorizeAttribute>()?.Policy);
    }
}
