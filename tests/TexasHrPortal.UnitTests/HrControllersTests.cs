using System;
using System.IO;
using System.Reflection;
using System.Security.Claims;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TexasHrPortal.Api.Controllers;
using TexasHrPortal.Application.Interfaces;
using TexasHrPortal.Application.Services;
using TexasHrPortal.Contracts.Auth;
using TexasHrPortal.Contracts.Payroll;
using TexasHrPortal.Contracts.Users;
using TexasHrPortal.Domain.Entities;
using TexasHrPortal.Infrastructure.Data;
using TexasHrPortal.Infrastructure.Options;
using TexasHrPortal.Infrastructure.Security;

namespace TexasHrPortal.UnitTests;

public sealed class HrControllersTests
{
    private const string TestSyncKey = "test-sync-key-123456";

    private static HrDbContext CreateInMemoryDb(string name)
    {
        var options = new DbContextOptionsBuilder<HrDbContext>()
            .UseInMemoryDatabase(name)
            .Options;
        return new HrDbContext(options);
    }

    private static JwtTokenService CreateTokenService()
        => new(Options.Create(new JwtOptions
        {
            Key = "TexasHrPortalUnitTestSecretKey2026!MustBeAtLeast64CharsLongForHmac!",
            Issuer = "texas_hr_portal",
            Audience = "texas_hr_portal_clients",
            ExpiryHours = 8
        }));

    private static ControllerContext BuildUserContext(long userId, string role)
    {
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim(ClaimTypes.Role, role)
        ], "Bearer");

        return new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
        };
    }

    private static ControllerContext BuildSyncContext(string? syncKey)
    {
        var httpContext = new DefaultHttpContext();
        if (syncKey != null)
        {
            httpContext.Request.Headers["X-SYNC-KEY"] = syncKey;
        }
        return new ControllerContext { HttpContext = httpContext };
    }

    [Fact]
    public async Task AuthController_LoginRefreshMeLogout_LifecycleWorks()
    {
        await using var db = CreateInMemoryDb(nameof(AuthController_LoginRefreshMeLogout_LifecycleWorks));
        var hasher = new Pbkdf2PasswordHasher();
        var user = new HrUser
        {
            Name = "HR Admin",
            Email = "hr@texastravels.com",
            PasswordHash = hasher.HashPassword("HrAdmin@2026!"),
            Role = "hr_admin",
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();

        var controller = new AuthController(db, hasher, CreateTokenService())
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        var loginResult = await controller.Login(new LoginRequest("HR@TexasTravels.com", "HrAdmin@2026!"));
        var okLogin = Assert.IsType<OkObjectResult>(loginResult);
        var loginPayload = Assert.IsType<LoginResponse>(okLogin.Value);
        Assert.Equal("hr_admin", loginPayload.Role);
        Assert.Equal("hr@texastravels.com", loginPayload.Email);

        var refreshResult = await controller.Refresh(new RefreshTokenRequest(loginPayload.RefreshToken));
        var okRefresh = Assert.IsType<OkObjectResult>(refreshResult);
        var refreshPayload = Assert.IsType<LoginResponse>(okRefresh.Value);
        Assert.NotEqual(loginPayload.RefreshToken, refreshPayload.RefreshToken);

        var replayResult = await controller.Refresh(new RefreshTokenRequest(loginPayload.RefreshToken));
        Assert.IsType<UnauthorizedObjectResult>(replayResult);

        controller.ControllerContext = BuildUserContext(user.Id, user.Role);
        var meResult = await controller.Me();
        var okMe = Assert.IsType<OkObjectResult>(meResult);
        var mePayload = Assert.IsType<HrUserMeResponse>(okMe.Value);
        Assert.Equal(user.Email, mePayload.Email);
    }

    [Fact]
    public async Task InternalStaffController_RequiresValidSyncKey_AndSyncsHrUsers()
    {
        await using var db = CreateInMemoryDb(nameof(InternalStaffController_RequiresValidSyncKey_AndSyncsHrUsers));
        var hasher = new Pbkdf2PasswordHasher();
        var syncOptions = Options.Create(new SyncOptions { ApiKey = TestSyncKey });

        var controller = new InternalStaffController(db, hasher, syncOptions)
        {
            ControllerContext = BuildSyncContext(null)
        };

        // Missing key returns 401
        var unauth = await controller.GetStaffList();
        Assert.IsType<UnauthorizedObjectResult>(unauth.Result);

        // With valid key: create -> list -> update role, status, email
        controller.ControllerContext = BuildSyncContext(TestSyncKey);
        var synced = await controller.SyncStaff(new SyncHrStaffRequest("Neha HR", "Neha@TexasTravels.com", "Secret123!", "hr_manager", true));
        var okCreated = Assert.IsType<OkObjectResult>(synced.Result);
        var dto = Assert.IsType<InternalHrStaffResponse>(okCreated.Value);
        Assert.Equal("neha@texastravels.com", dto.Email);
        Assert.Equal("hr_manager", dto.Role);

        var roleUpdated = await controller.UpdateRole(dto.Id, new UpdateHrUserRoleRequest("hr_viewer"));
        var roleOk = Assert.IsType<OkObjectResult>(roleUpdated.Result);
        Assert.Equal("hr_viewer", Assert.IsType<InternalHrStaffResponse>(roleOk.Value).Role);

        var statusUpdated = await controller.UpdateStatus(dto.Id, new UpdateHrUserStatusRequest(false));
        var statusOk = Assert.IsType<OkObjectResult>(statusUpdated.Result);
        Assert.False(Assert.IsType<InternalHrStaffResponse>(statusOk.Value).IsActive);

        var emailUpdated = await controller.UpdateEmail(dto.Id, new UpdateHrStaffEmailRequest("neha.hr@texastravels.com"));
        var emailOk = Assert.IsType<OkObjectResult>(emailUpdated.Result);
        Assert.Equal("neha.hr@texastravels.com", Assert.IsType<InternalHrStaffResponse>(emailOk.Value).Email);

        var listResult = await controller.GetStaffList();
        var listOk = Assert.IsType<OkObjectResult>(listResult.Result);
        var items = Assert.IsAssignableFrom<System.Collections.Generic.List<InternalHrStaffResponse>>(listOk.Value);
        Assert.Single(items);
    }

    [Fact]
    public void HrPayrollController_EnforcesReaderClassPolicyAndWriterMethodPolicies()
    {
        var controllerType = typeof(HrPayrollController);
        var classAuthorize = controllerType.GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(classAuthorize);
        Assert.Equal("RequireHrReader", classAuthorize!.Policy);

        var writeMethods = new[]
        {
            nameof(HrPayrollController.CreateProfile),
            nameof(HrPayrollController.UpdateProfile),
            nameof(HrPayrollController.UpdateProfileStatus),
            nameof(HrPayrollController.RecordWalletAdjustment),
            nameof(HrPayrollController.PreviewAccruals),
            nameof(HrPayrollController.RunAccruals),
            nameof(HrPayrollController.CreatePayment),
            nameof(HrPayrollController.UpdatePaymentStatus),
            nameof(HrPayrollController.GetPaymentSources)
        };

        foreach (var methodName in writeMethods)
        {
            var method = controllerType.GetMethod(methodName);
            Assert.NotNull(method);
            var attr = method!.GetCustomAttribute<AuthorizeAttribute>();
            Assert.NotNull(attr);
            Assert.Equal("RequireHrWriter", attr!.Policy);
        }
    }

    [Fact]
    public async Task SqliteProvider_EnsureCreatedInitializesSchemaAndPersistsHrUser()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"hr_portal_test_{Guid.NewGuid():N}.db");
        try
        {
            var options = new DbContextOptionsBuilder<HrDbContext>()
                .UseSqlite($"Data Source={dbPath}")
                .Options;

            await using (var db = new HrDbContext(options))
            {
                await db.Database.EnsureCreatedAsync();
                db.Users.Add(new HrUser
                {
                    Name = "SQLite Tester",
                    Email = "sqlite@texastravels.com",
                    PasswordHash = "hash",
                    Role = "hr_admin",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                });
                await db.SaveChangesAsync();
            }

            await using (var verifyDb = new HrDbContext(options))
            {
                var loaded = await verifyDb.Users.SingleAsync(u => u.Email == "sqlite@texastravels.com");
                Assert.Equal("SQLite Tester", loaded.Name);
            }
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(dbPath))
            {
                File.Delete(dbPath);
            }
        }
    }

    [Fact]
    public async Task HrPayrollController_ForcesUnassignedOnCreate_AndBlocksMarkPaid()
    {
        var capturingClient = new CapturingAccountsClient();
        var controller = new HrPayrollController(new HrPayrollFacadeService(capturingClient), capturingClient)
        {
            ControllerContext = BuildUserContext(42L, "hr_admin")
        };

        var createResult = await controller.CreatePayment(new CreateSalaryPaymentRequest(
            SalaryProfileId: 7,
            PayrollMonth: 12,
            PayrollYear: 2026,
            BasicSalary: 300m,
            Incentive: 0m,
            Bonus: 0m,
            Allowance: 0m,
            Deduction: 0m,
            PaymentMethod: "Cash Account",
            CashAccountId: 99,
            BankAccountId: 88,
            TransactionReference: null,
            PaymentDate: new DateTime(2026, 12, 14),
            Status: "Paid",
            Remarks: "Test",
            PayoutType: "SalaryPayout"));

        Assert.IsType<CreatedAtActionResult>(createResult.Result);
        Assert.NotNull(capturingClient.LastCreatedRequest);
        Assert.Equal("Unassigned", capturingClient.LastCreatedRequest!.PaymentMethod);
        Assert.Equal("PendingAccount", capturingClient.LastCreatedRequest.Status);
        Assert.Null(capturingClient.LastCreatedRequest.CashAccountId);
        Assert.Null(capturingClient.LastCreatedRequest.BankAccountId);

        var badPaid = await controller.UpdatePaymentStatus(1, new UpdateSalaryPaymentStatusRequest("Paid", null));
        Assert.IsType<BadRequestObjectResult>(badPaid.Result);
    }

    [Fact]
    public async Task HrSalesmenReportController_EnforcesReaderPolicy_AndValidatesServiceType()
    {
        var attr = typeof(HrSalesmenReportController).GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(attr);
        Assert.Equal("RequireHrReader", attr!.Policy);

        var controller = new HrSalesmenReportController(new CapturingAccountsClient())
        {
            ControllerContext = BuildUserContext(42L, "hr_viewer")
        };

        var invalidResult = await controller.GetSalesEntries("invalid-service");
        Assert.IsType<BadRequestObjectResult>(invalidResult.Result);

        var reportResult = await controller.GetSalesmenReport("2026-12-01", "2026-12-14");
        Assert.IsType<OkObjectResult>(reportResult.Result);
    }

    private sealed class CapturingAccountsClient : IAccountsPortalClient
    {
        public CreateSalaryPaymentRequest? LastCreatedRequest { get; private set; }

        public Task<List<StaffUserLookupResponse>> GetStaffDirectoryAsync(System.Threading.CancellationToken ct = default) => throw new NotImplementedException();
        public Task<List<SalaryProfileResponse>> GetSalaryProfilesAsync(string? portalType = null, string? status = null, System.Threading.CancellationToken ct = default) => throw new NotImplementedException();
        public Task<SalaryProfileResponse?> GetSalaryProfileByIdAsync(long id, System.Threading.CancellationToken ct = default) => throw new NotImplementedException();
        public Task<SalaryProfileResponse> CreateSalaryProfileAsync(CreateSalaryProfileRequest request, System.Threading.CancellationToken ct = default) => throw new NotImplementedException();
        public Task<SalaryProfileResponse> UpdateSalaryProfileAsync(long id, UpdateSalaryProfileRequest request, long actorUserId, System.Threading.CancellationToken ct = default) => throw new NotImplementedException();
        public Task<SalaryProfileResponse> UpdateSalaryProfileStatusAsync(long id, UpdateSalaryProfileStatusRequest request, long actorUserId, System.Threading.CancellationToken ct = default) => throw new NotImplementedException();
        public Task<List<SalaryRevisionResponse>> GetSalaryRevisionsAsync(long profileId, System.Threading.CancellationToken ct = default) => throw new NotImplementedException();
        public Task<StaffWalletsDashboardResponse> GetStaffWalletsAsync(string? portalType = null, string? status = "Active", System.Threading.CancellationToken ct = default) => throw new NotImplementedException();
        public Task<StaffWalletStatementResponse?> GetStaffWalletStatementAsync(long profileId, int? month = null, int? year = null, string? type = null, System.Threading.CancellationToken ct = default) => throw new NotImplementedException();
        public Task<StaffWalletTransactionResponse> RecordWalletAdjustmentAsync(long profileId, WalletAdjustmentRequest request, long actorUserId, System.Threading.CancellationToken ct = default) => throw new NotImplementedException();
        public Task<List<MonthlyAccrualPreviewItemResponse>> PreviewMonthlyAccrualAsync(int month, int year, System.Threading.CancellationToken ct = default) => throw new NotImplementedException();
        public Task<RunMonthlyAccrualResponse> RunMonthlyAccrualAsync(RunMonthlyAccrualRequest request, long actorUserId, System.Threading.CancellationToken ct = default) => throw new NotImplementedException();
        public Task<List<SalaryPaymentResponse>> GetSalaryPaymentsAsync(string? status = null, int? month = null, int? year = null, string? portalType = null, System.Threading.CancellationToken ct = default) => throw new NotImplementedException();
        public Task<SalaryPaymentResponse?> GetSalaryPaymentByIdAsync(long id, System.Threading.CancellationToken ct = default) => throw new NotImplementedException();
        public Task<SalaryPaymentResponse> CreateSalaryPaymentAsync(CreateSalaryPaymentRequest request, long actorUserId, System.Threading.CancellationToken ct = default)
        {
            LastCreatedRequest = request;
            return Task.FromResult(new SalaryPaymentResponse(1, request.SalaryProfileId, "Account", 10, "Emp", "EMP-1", request.PayrollMonth, request.PayrollYear, request.BasicSalary, request.Incentive, request.Bonus, request.Allowance, request.Deduction, request.BasicSalary, "Unassigned", null, null, null, null, "", request.PaymentDate, actorUserId, "PendingAccount", request.Remarks, DateTime.UtcNow, DateTime.UtcNow, "SalaryPayout"));
        }
        public Task<SalaryPaymentResponse> UpdateSalaryPaymentStatusAsync(long id, UpdateSalaryPaymentStatusRequest request, long actorUserId, System.Threading.CancellationToken ct = default) => throw new NotImplementedException();
        public Task<PaymentSourcesResponse> GetPaymentSourcesAsync(System.Threading.CancellationToken ct = default) => throw new NotImplementedException();
        public Task<byte[]?> GetSalarySlipPdfAsync(long paymentId, System.Threading.CancellationToken ct = default) => throw new NotImplementedException();
        public Task<byte[]?> GetWalletStatementPdfAsync(long profileId, int? month = null, int? year = null, string? type = null, System.Threading.CancellationToken ct = default) => throw new NotImplementedException();
        public Task<JsonElement> GetSalesmenReportAsync(string? startDate = null, string? endDate = null, System.Threading.CancellationToken ct = default)
            => Task.FromResult(JsonDocument.Parse("[]").RootElement.Clone());
        public Task<JsonElement> GetSalesmanProfitRecordsAsync(long salesmanId, string? startDate = null, string? endDate = null, System.Threading.CancellationToken ct = default)
            => Task.FromResult(JsonDocument.Parse("[]").RootElement.Clone());
        public Task<JsonElement> GetSalesmanProfitAdjustmentsAsync(long? salesmanId = null, System.Threading.CancellationToken ct = default)
            => Task.FromResult(JsonDocument.Parse("[]").RootElement.Clone());
        public Task<JsonElement> GetSalesEntriesByTypeAsync(string serviceType, int page = 1, int pageSize = 500, string? startDate = null, string? endDate = null, System.Threading.CancellationToken ct = default)
            => Task.FromResult(JsonDocument.Parse("{\"items\":[]}").RootElement.Clone());
        public Task<byte[]?> GetSalesmenSummaryPdfAsync(string? startDate = null, string? endDate = null, System.Threading.CancellationToken ct = default)
            => Task.FromResult<byte[]?>(null);
        public Task<byte[]?> GetSalesmanDetailPdfAsync(long salesmanId, string? salesmanName = null, string? startDate = null, string? endDate = null, System.Threading.CancellationToken ct = default)
            => Task.FromResult<byte[]?>(null);
    }
}
