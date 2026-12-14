using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using TexasHrPortal.Contracts.Payroll;

namespace TexasHrPortal.Application.Interfaces;

public interface IAccountsPortalClient
{
    Task<List<StaffUserLookupResponse>> GetStaffDirectoryAsync(CancellationToken ct = default);
    Task<List<SalaryProfileResponse>> GetSalaryProfilesAsync(string? portalType = null, string? status = null, CancellationToken ct = default);
    Task<SalaryProfileResponse?> GetSalaryProfileByIdAsync(long id, CancellationToken ct = default);
    Task<SalaryProfileResponse> CreateSalaryProfileAsync(CreateSalaryProfileRequest request, CancellationToken ct = default);
    Task<SalaryProfileResponse> UpdateSalaryProfileAsync(long id, UpdateSalaryProfileRequest request, long actorUserId, CancellationToken ct = default);
    Task<SalaryProfileResponse> UpdateSalaryProfileStatusAsync(long id, UpdateSalaryProfileStatusRequest request, long actorUserId, CancellationToken ct = default);
    Task<List<SalaryRevisionResponse>> GetSalaryRevisionsAsync(long profileId, CancellationToken ct = default);
    Task<StaffWalletsDashboardResponse> GetStaffWalletsAsync(string? portalType = null, string? status = "Active", CancellationToken ct = default);
    Task<StaffWalletStatementResponse?> GetStaffWalletStatementAsync(long profileId, int? month = null, int? year = null, string? type = null, CancellationToken ct = default);
    Task<StaffWalletTransactionResponse> RecordWalletAdjustmentAsync(long profileId, WalletAdjustmentRequest request, long actorUserId, CancellationToken ct = default);
    Task<List<MonthlyAccrualPreviewItemResponse>> PreviewMonthlyAccrualAsync(int month, int year, CancellationToken ct = default);
    Task<RunMonthlyAccrualResponse> RunMonthlyAccrualAsync(RunMonthlyAccrualRequest request, long actorUserId, CancellationToken ct = default);
    Task<List<SalaryPaymentResponse>> GetSalaryPaymentsAsync(string? status = null, int? month = null, int? year = null, string? portalType = null, CancellationToken ct = default);
    Task<SalaryPaymentResponse?> GetSalaryPaymentByIdAsync(long id, CancellationToken ct = default);
    Task<SalaryPaymentResponse> CreateSalaryPaymentAsync(CreateSalaryPaymentRequest request, long actorUserId, CancellationToken ct = default);
    Task<SalaryPaymentResponse> UpdateSalaryPaymentStatusAsync(long id, UpdateSalaryPaymentStatusRequest request, long actorUserId, CancellationToken ct = default);
    Task<PaymentSourcesResponse> GetPaymentSourcesAsync(CancellationToken ct = default);
    Task<byte[]?> GetSalarySlipPdfAsync(long paymentId, CancellationToken ct = default);
    Task<byte[]?> GetWalletStatementPdfAsync(long profileId, int? month = null, int? year = null, string? type = null, CancellationToken ct = default);
    Task<JsonElement> GetSalesmenReportAsync(string? startDate = null, string? endDate = null, CancellationToken ct = default);
    Task<JsonElement> GetSalesmanProfitRecordsAsync(long salesmanId, string? startDate = null, string? endDate = null, CancellationToken ct = default);
    Task<JsonElement> GetSalesmanProfitAdjustmentsAsync(long? salesmanId = null, CancellationToken ct = default);
    Task<JsonElement> GetSalesEntriesByTypeAsync(string serviceType, int page = 1, int pageSize = 500, string? startDate = null, string? endDate = null, CancellationToken ct = default);
    Task<byte[]?> GetSalesmenSummaryPdfAsync(string? startDate = null, string? endDate = null, CancellationToken ct = default);
    Task<byte[]?> GetSalesmanDetailPdfAsync(long salesmanId, string? salesmanName = null, string? startDate = null, string? endDate = null, CancellationToken ct = default);
}
