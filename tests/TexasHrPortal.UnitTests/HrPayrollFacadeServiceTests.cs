using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using TexasHrPortal.Application.Interfaces;
using TexasHrPortal.Application.Services;
using TexasHrPortal.Contracts.Payroll;

namespace TexasHrPortal.UnitTests;

public sealed class HrPayrollFacadeServiceTests
{
    private sealed class StubAccountsPortalClient : IAccountsPortalClient
    {
        public List<StaffUserLookupResponse> Directory { get; set; } = new();
        public List<SalaryProfileResponse> Profiles { get; set; } = new();
        public StaffWalletsDashboardResponse Wallets { get; set; } = new(0m, 0m, 0m, 0, 0, 0, new());
        public List<SalaryPaymentResponse> Payments { get; set; } = new();
        public StaffWalletStatementResponse? Statement { get; set; }
        public List<SalaryRevisionResponse> Revisions { get; set; } = new();

        public Task<List<StaffUserLookupResponse>> GetStaffDirectoryAsync(CancellationToken ct = default)
            => Task.FromResult(Directory);

        public Task<List<SalaryProfileResponse>> GetSalaryProfilesAsync(string? portalType = null, string? status = null, CancellationToken ct = default)
            => Task.FromResult(Profiles);

        public Task<SalaryProfileResponse?> GetSalaryProfileByIdAsync(long id, CancellationToken ct = default)
            => Task.FromResult(Profiles.FirstOrDefault(p => p.Id == id));

        public Task<SalaryProfileResponse> CreateSalaryProfileAsync(CreateSalaryProfileRequest request, CancellationToken ct = default)
            => throw new NotImplementedException();

        public Task<SalaryProfileResponse> UpdateSalaryProfileAsync(long id, UpdateSalaryProfileRequest request, long actorUserId, CancellationToken ct = default)
            => throw new NotImplementedException();

        public Task<SalaryProfileResponse> UpdateSalaryProfileStatusAsync(long id, UpdateSalaryProfileStatusRequest request, long actorUserId, CancellationToken ct = default)
            => throw new NotImplementedException();

        public Task<List<SalaryRevisionResponse>> GetSalaryRevisionsAsync(long profileId, CancellationToken ct = default)
            => Task.FromResult(Revisions.Where(r => r.SalaryProfileId == profileId).ToList());

        public Task<StaffWalletsDashboardResponse> GetStaffWalletsAsync(string? portalType = null, string? status = "Active", CancellationToken ct = default)
            => Task.FromResult(Wallets);

        public Task<StaffWalletStatementResponse?> GetStaffWalletStatementAsync(long profileId, int? month = null, int? year = null, string? type = null, CancellationToken ct = default)
            => Task.FromResult(Statement);

        public Task<StaffWalletTransactionResponse> RecordWalletAdjustmentAsync(long profileId, WalletAdjustmentRequest request, long actorUserId, CancellationToken ct = default)
            => throw new NotImplementedException();

        public Task<List<MonthlyAccrualPreviewItemResponse>> PreviewMonthlyAccrualAsync(int month, int year, CancellationToken ct = default)
            => throw new NotImplementedException();

        public Task<RunMonthlyAccrualResponse> RunMonthlyAccrualAsync(RunMonthlyAccrualRequest request, long actorUserId, CancellationToken ct = default)
            => throw new NotImplementedException();

        public Task<List<SalaryPaymentResponse>> GetSalaryPaymentsAsync(string? status = null, int? month = null, int? year = null, string? portalType = null, CancellationToken ct = default)
        {
            var items = string.IsNullOrWhiteSpace(portalType)
                ? Payments
                : Payments.Where(p => string.Equals(p.PortalType, portalType, StringComparison.OrdinalIgnoreCase)).ToList();
            return Task.FromResult(items);
        }

        public Task<SalaryPaymentResponse?> GetSalaryPaymentByIdAsync(long id, CancellationToken ct = default)
            => Task.FromResult(Payments.FirstOrDefault(p => p.Id == id));

        public Task<SalaryPaymentResponse> CreateSalaryPaymentAsync(CreateSalaryPaymentRequest request, long actorUserId, CancellationToken ct = default)
            => throw new NotImplementedException();

        public Task<SalaryPaymentResponse> UpdateSalaryPaymentStatusAsync(long id, UpdateSalaryPaymentStatusRequest request, long actorUserId, CancellationToken ct = default)
            => throw new NotImplementedException();

        public Task<PaymentSourcesResponse> GetPaymentSourcesAsync(CancellationToken ct = default)
            => throw new NotImplementedException();

        public Task<byte[]?> GetSalarySlipPdfAsync(long paymentId, CancellationToken ct = default)
            => Task.FromResult<byte[]?>(null);

        public Task<byte[]?> GetWalletStatementPdfAsync(long profileId, int? month = null, int? year = null, string? type = null, CancellationToken ct = default)
            => Task.FromResult<byte[]?>(null);

        public Task<JsonElement> GetSalesmenReportAsync(string? startDate = null, string? endDate = null, CancellationToken ct = default)
            => throw new NotImplementedException();

        public Task<JsonElement> GetSalesmanProfitRecordsAsync(long salesmanId, string? startDate = null, string? endDate = null, CancellationToken ct = default)
            => throw new NotImplementedException();

        public Task<JsonElement> GetSalesmanProfitAdjustmentsAsync(long? salesmanId = null, CancellationToken ct = default)
            => throw new NotImplementedException();

        public Task<JsonElement> GetSalesEntriesByTypeAsync(string serviceType, int page = 1, int pageSize = 500, string? startDate = null, string? endDate = null, CancellationToken ct = default)
            => throw new NotImplementedException();

        public Task<byte[]?> GetSalesmenSummaryPdfAsync(string? startDate = null, string? endDate = null, CancellationToken ct = default)
            => Task.FromResult<byte[]?>(null);

        public Task<byte[]?> GetSalesmanDetailPdfAsync(long salesmanId, string? salesmanName = null, string? startDate = null, string? endDate = null, CancellationToken ct = default)
            => Task.FromResult<byte[]?>(null);
    }

    private static StubAccountsPortalClient CreateSeededStub()
    {
        var now = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
        return new StubAccountsPortalClient
        {
            Directory =
            [
                new StaffUserLookupResponse("Sales", 10, "Ali Hassan", "ali@texastravels.com", "salesman"),
                new StaffUserLookupResponse("Sales", 11, "Sara Noor", "sara@texastravels.com", "salesman"),
                new StaffUserLookupResponse("Account", 20, "Neha Khan", "neha@texastravels.com", "accountant"),
                new StaffUserLookupResponse("Operational", 30, "Omar Tariq", "omar@texastravels.com", "ops_agent")
            ],
            Profiles =
            [
                new SalaryProfileResponse(1, "Sales", 10, "Ali Hassan", "ali@texastravels.com", "EMP-S10", 400m, 50m, "BHD", now, null, "Active", null, now, null, -350m, "Senior Sales"),
                new SalaryProfileResponse(2, "Account", 20, "Neha Khan", "neha@texastravels.com", "EMP-A20", 500m, 100m, "BHD", now, null, "Active", null, now, null, 120m, "Accountant"),
                new SalaryProfileResponse(3, "Other", 99, "Driver Zaid", "zaid@texastravels.com", "EMP-O99", 250m, 0m, "BHD", now, null, "Inactive", null, now, null, 0m, "Driver")
            ],
            Wallets = new StaffWalletsDashboardResponse(
                TotalOwedToStaff: 350m,
                TotalAdvancesPaid: 120m,
                NetWalletBalance: -230m,
                OwedStaffCount: 1,
                AdvanceStaffCount: 1,
                SettledStaffCount: 0,
                Wallets:
                [
                    new StaffWalletSummaryResponse(1, "Sales", 10, "Ali Hassan", "ali@texastravels.com", "EMP-S10", 400m, 50m, "BHD", -350m, "Owed", now, "Active", 12, 2026, now, "Senior Sales"),
                    new StaffWalletSummaryResponse(2, "Account", 20, "Neha Khan", "neha@texastravels.com", "EMP-A20", 500m, 100m, "BHD", 120m, "Advance", now, "Active", 12, 2026, now, "Accountant")
                ]),
            Revisions =
            [
                new SalaryRevisionResponse(11, 1, 350m, 400m, 25m, 50m, "Annual Appraisal", now, 1, now),
                new SalaryRevisionResponse(10, 1, 300m, 350m, 0m, 25m, "Probation Complete", now.AddMonths(-6), 1, now.AddMonths(-6))
            ],
            Payments =
            [
                new SalaryPaymentResponse(101, 1, "Sales", 10, "Ali Hassan", "EMP-S10", 12, 2026, 400m, 50m, 0m, 0m, 0m, 450m, "Bank Account", null, null, 2, "BBK", "TXN-101", now.AddDays(2), 1, "Paid", null, now, null, "SalaryPayout"),
                new SalaryPaymentResponse(102, 2, "Account", 20, "Neha Khan", "EMP-A20", 12, 2026, 0m, 0m, 0m, 0m, 0m, 120m, "Cash Account", 1, "Main Cash", null, null, "TXN-102", now.AddDays(5), 1, "Paid", "Advance", now, null, "Advance")
            ]
        };
    }

    [Fact]
    public async Task GetDashboardAsync_AggregatesCrossPortalMetricsAndUnconfiguredStaff()
    {
        var facade = new HrPayrollFacadeService(CreateSeededStub());

        var dashboard = await facade.GetDashboardAsync();

        Assert.Equal(4, dashboard.TotalDirectoryStaff);
        Assert.Equal(2, dashboard.ActiveSalaryProfiles);
        Assert.Equal(2, dashboard.UnconfiguredStaffCount); // Sales #11 + Operational #30
        Assert.Equal(1050m, dashboard.MonthlyPayrollCommitment); // (400+50) + (500+100)
        Assert.Equal(350m, dashboard.TotalOwedToStaff);
        Assert.Equal(120m, dashboard.TotalAdvancesPaid);
        Assert.Equal(-230m, dashboard.NetWalletBalance);
        Assert.Equal(2, dashboard.RecentPayments.Count);
        Assert.Equal(102, dashboard.RecentPayments[0].Id); // Most recent first

        var salesBreakdown = dashboard.PortalBreakdown.Single(x => x.PortalType == "Sales");
        Assert.Equal(2, salesBreakdown.StaffCount);
        Assert.Equal(1, salesBreakdown.ProfiledCount);
        Assert.Equal(1, salesBreakdown.ActiveProfileCount);
        Assert.Equal(450m, salesBreakdown.MonthlyCommitment);
        Assert.Equal(350m, salesBreakdown.OwedToStaff);

        var opsBreakdown = dashboard.PortalBreakdown.Single(x => x.PortalType == "Operational");
        Assert.Equal(1, opsBreakdown.StaffCount);
        Assert.Equal(0, opsBreakdown.ProfiledCount);
    }

    [Fact]
    public async Task GetStaffDirectoryAsync_MergesStandaloneProfilesAndAppliesFilters()
    {
        var facade = new HrPayrollFacadeService(CreateSeededStub());

        var all = await facade.GetStaffDirectoryAsync();
        Assert.Equal(5, all.Count); // 4 directory users + 1 standalone "Other" profile

        var unconfigured = await facade.GetStaffDirectoryAsync(profileState: "unconfigured");
        Assert.Equal(2, unconfigured.Count);
        Assert.All(unconfigured, item => Assert.False(item.HasSalaryProfile));

        var owed = await facade.GetStaffDirectoryAsync(balanceState: "Owed");
        Assert.Single(owed);
        Assert.Equal("Ali Hassan", owed[0].Name);

        var searched = await facade.GetStaffDirectoryAsync(search: "EMP-O99");
        Assert.Single(searched);
        Assert.Equal("Driver Zaid", searched[0].Name);
        Assert.Equal("Settled", searched[0].WalletStatus);
    }

    [Fact]
    public async Task GetEmployeeDossierAsync_ReturnsNullWhenMissing_AndFiltersPaymentsToProfile()
    {
        var stub = CreateSeededStub();
        var facade = new HrPayrollFacadeService(stub);

        var missing = await facade.GetEmployeeDossierAsync(999);
        Assert.Null(missing);

        var dossier = await facade.GetEmployeeDossierAsync(1);
        Assert.NotNull(dossier);
        Assert.Equal("Ali Hassan", dossier!.Profile.EmployeeName);
        Assert.Equal("Owed", dossier.Statement.Profile.WalletStatus);
        Assert.Equal(2, dossier.Revisions.Count);
        Assert.Equal(11, dossier.Revisions[0].Id);
        Assert.Single(dossier.Payments);
        Assert.Equal(101, dossier.Payments[0].Id);
    }
}
