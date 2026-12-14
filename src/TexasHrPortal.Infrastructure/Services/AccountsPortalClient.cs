using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using TexasHrPortal.Application.Exceptions;
using TexasHrPortal.Application.Interfaces;
using TexasHrPortal.Contracts.Payroll;
using TexasHrPortal.Infrastructure.Options;

namespace TexasHrPortal.Infrastructure.Services;

public sealed class AccountsPortalClient : IAccountsPortalClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly HttpClient _http;
    private readonly AccountsPortalOptions _options;

    public AccountsPortalClient(HttpClient http, IOptions<AccountsPortalOptions> options)
    {
        _http = http;
        _options = options.Value;
    }

    public async Task<List<StaffUserLookupResponse>> GetStaffDirectoryAsync(CancellationToken ct = default)
        => await GetAsync<List<StaffUserLookupResponse>>("api/public/payroll/staff-directory", ct) ?? new();

    public async Task<List<SalaryProfileResponse>> GetSalaryProfilesAsync(string? portalType = null, string? status = null, CancellationToken ct = default)
    {
        var qs = BuildQuery(("portalType", portalType), ("status", status));
        return await GetAsync<List<SalaryProfileResponse>>($"api/public/payroll/profiles{qs}", ct) ?? new();
    }

    public Task<SalaryProfileResponse?> GetSalaryProfileByIdAsync(long id, CancellationToken ct = default)
        => GetOptionalAsync<SalaryProfileResponse>($"api/public/payroll/profiles/{id}", ct);

    public Task<SalaryProfileResponse> CreateSalaryProfileAsync(CreateSalaryProfileRequest request, CancellationToken ct = default)
        => SendJsonAsync<SalaryProfileResponse>(HttpMethod.Post, "api/public/payroll/profiles", request, ct);

    public Task<SalaryProfileResponse> UpdateSalaryProfileAsync(long id, UpdateSalaryProfileRequest request, long actorUserId, CancellationToken ct = default)
        => SendJsonAsync<SalaryProfileResponse>(HttpMethod.Put, $"api/public/payroll/profiles/{id}?actorUserId={actorUserId}", request, ct);

    public Task<SalaryProfileResponse> UpdateSalaryProfileStatusAsync(long id, UpdateSalaryProfileStatusRequest request, long actorUserId, CancellationToken ct = default)
        => SendJsonAsync<SalaryProfileResponse>(HttpMethod.Put, $"api/public/payroll/profiles/{id}/status?actorUserId={actorUserId}", request, ct);

    public async Task<List<SalaryRevisionResponse>> GetSalaryRevisionsAsync(long profileId, CancellationToken ct = default)
        => await GetAsync<List<SalaryRevisionResponse>>($"api/public/payroll/profiles/{profileId}/revisions", ct) ?? new();

    public async Task<StaffWalletsDashboardResponse> GetStaffWalletsAsync(string? portalType = null, string? status = "Active", CancellationToken ct = default)
    {
        var qs = BuildQuery(("portalType", portalType), ("status", status));
        return await GetAsync<StaffWalletsDashboardResponse>($"api/public/payroll/wallets{qs}", ct)
            ?? new StaffWalletsDashboardResponse(0m, 0m, 0m, 0, 0, 0, new());
    }

    public Task<StaffWalletStatementResponse?> GetStaffWalletStatementAsync(long profileId, int? month = null, int? year = null, string? type = null, CancellationToken ct = default)
    {
        var qs = BuildQuery(("month", month?.ToString()), ("year", year?.ToString()), ("type", type));
        return GetOptionalAsync<StaffWalletStatementResponse>($"api/public/payroll/wallets/{profileId}/statement{qs}", ct);
    }

    public Task<StaffWalletTransactionResponse> RecordWalletAdjustmentAsync(long profileId, WalletAdjustmentRequest request, long actorUserId, CancellationToken ct = default)
        => SendJsonAsync<StaffWalletTransactionResponse>(HttpMethod.Post, $"api/public/payroll/wallets/{profileId}/adjustments?actorUserId={actorUserId}", request, ct);

    public async Task<List<MonthlyAccrualPreviewItemResponse>> PreviewMonthlyAccrualAsync(int month, int year, CancellationToken ct = default)
        => await GetAsync<List<MonthlyAccrualPreviewItemResponse>>($"api/public/payroll/accruals/preview?month={month}&year={year}", ct) ?? new();

    public Task<RunMonthlyAccrualResponse> RunMonthlyAccrualAsync(RunMonthlyAccrualRequest request, long actorUserId, CancellationToken ct = default)
        => SendJsonAsync<RunMonthlyAccrualResponse>(HttpMethod.Post, $"api/public/payroll/accruals?actorUserId={actorUserId}", request, ct);

    public async Task<List<SalaryPaymentResponse>> GetSalaryPaymentsAsync(string? status = null, int? month = null, int? year = null, string? portalType = null, CancellationToken ct = default)
    {
        var qs = BuildQuery(("status", status), ("month", month?.ToString()), ("year", year?.ToString()), ("portalType", portalType));
        return await GetAsync<List<SalaryPaymentResponse>>($"api/public/payroll/payments{qs}", ct) ?? new();
    }

    public Task<SalaryPaymentResponse?> GetSalaryPaymentByIdAsync(long id, CancellationToken ct = default)
        => GetOptionalAsync<SalaryPaymentResponse>($"api/public/payroll/payments/{id}", ct);

    public Task<SalaryPaymentResponse> CreateSalaryPaymentAsync(CreateSalaryPaymentRequest request, long actorUserId, CancellationToken ct = default)
        => SendJsonAsync<SalaryPaymentResponse>(HttpMethod.Post, $"api/public/payroll/payments?actorUserId={actorUserId}", request, ct);

    public Task<SalaryPaymentResponse> UpdateSalaryPaymentStatusAsync(long id, UpdateSalaryPaymentStatusRequest request, long actorUserId, CancellationToken ct = default)
        => SendJsonAsync<SalaryPaymentResponse>(HttpMethod.Put, $"api/public/payroll/payments/{id}/status?actorUserId={actorUserId}", request, ct);

    public async Task<PaymentSourcesResponse> GetPaymentSourcesAsync(CancellationToken ct = default)
        => await GetAsync<PaymentSourcesResponse>("api/public/payroll/payment-sources", ct)
            ?? new PaymentSourcesResponse(new(), new());

    public Task<byte[]?> GetSalarySlipPdfAsync(long paymentId, CancellationToken ct = default)
        => GetBytesOptionalAsync($"api/public/payroll/documents/slip/{paymentId}/pdf", ct);

    public Task<byte[]?> GetWalletStatementPdfAsync(long profileId, int? month = null, int? year = null, string? type = null, CancellationToken ct = default)
    {
        var qs = BuildQuery(("month", month?.ToString()), ("year", year?.ToString()), ("type", type));
        return GetBytesOptionalAsync($"api/public/payroll/documents/wallet/{profileId}/statement/pdf{qs}", ct);
    }

    public async Task<JsonElement> GetSalesmenReportAsync(string? startDate = null, string? endDate = null, CancellationToken ct = default)
    {
        var qs = BuildQuery(("startDate", startDate), ("endDate", endDate));
        return await GetJsonElementAsync($"api/public/reports/salesmen{qs}", ct);
    }

    public async Task<JsonElement> GetSalesmanProfitRecordsAsync(long salesmanId, string? startDate = null, string? endDate = null, CancellationToken ct = default)
    {
        var qs = BuildQuery(("startDate", startDate), ("endDate", endDate));
        return await GetJsonElementAsync($"api/public/reports/salesmen/{salesmanId}/profit-records{qs}", ct);
    }

    public async Task<JsonElement> GetSalesmanProfitAdjustmentsAsync(long? salesmanId = null, CancellationToken ct = default)
    {
        var qs = BuildQuery(("salesmanId", salesmanId?.ToString()));
        return await GetJsonElementAsync($"api/public/reports/salesmen/profit-adjustments{qs}", ct);
    }

    public async Task<JsonElement> GetSalesEntriesByTypeAsync(string serviceType, int page = 1, int pageSize = 500, string? startDate = null, string? endDate = null, CancellationToken ct = default)
    {
        var qs = BuildQuery(("page", page.ToString()), ("pageSize", pageSize.ToString()), ("startDate", startDate), ("endDate", endDate));
        return await GetJsonElementAsync($"api/public/reports/salesmen/entries/{Uri.EscapeDataString(serviceType)}{qs}", ct);
    }

    public Task<byte[]?> GetSalesmenSummaryPdfAsync(string? startDate = null, string? endDate = null, CancellationToken ct = default)
    {
        var qs = BuildQuery(("startDate", startDate), ("endDate", endDate));
        return GetBytesOptionalAsync($"api/public/reports/salesmen/summary/pdf{qs}", ct);
    }

    public Task<byte[]?> GetSalesmanDetailPdfAsync(long salesmanId, string? salesmanName = null, string? startDate = null, string? endDate = null, CancellationToken ct = default)
    {
        var qs = BuildQuery(("salesmanName", salesmanName), ("startDate", startDate), ("endDate", endDate));
        return GetBytesOptionalAsync($"api/public/reports/salesmen/{salesmanId}/detail/pdf{qs}", ct);
    }

    private async Task<JsonElement> GetJsonElementAsync(string relativeUrl, CancellationToken ct)
    {
        using var req = CreateRequest(HttpMethod.Get, relativeUrl);
        using var res = await SendAsync(req, ct);
        await EnsureSuccessAsync(res, ct);
        await using var stream = await res.Content.ReadAsStreamAsync(ct);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
        return doc.RootElement.Clone();
    }

    private HttpRequestMessage CreateRequest(HttpMethod method, string relativeUrl)
    {
        var req = new HttpRequestMessage(method, relativeUrl);
        if (!string.IsNullOrWhiteSpace(_options.ServiceKey))
        {
            req.Headers.Add("X-OPS-KEY", _options.ServiceKey);
        }
        return req;
    }

    private async Task<T?> GetAsync<T>(string relativeUrl, CancellationToken ct)
    {
        using var req = CreateRequest(HttpMethod.Get, relativeUrl);
        using var res = await SendAsync(req, ct);
        await EnsureSuccessAsync(res, ct);
        return await ReadJsonAsync<T>(res, relativeUrl, ct);
    }

    private async Task<T?> GetOptionalAsync<T>(string relativeUrl, CancellationToken ct)
    {
        using var req = CreateRequest(HttpMethod.Get, relativeUrl);
        using var res = await SendAsync(req, ct);
        if (res.StatusCode == HttpStatusCode.NotFound) return default;
        await EnsureSuccessAsync(res, ct);
        return await ReadJsonAsync<T>(res, relativeUrl, ct);
    }

    private async Task<byte[]?> GetBytesOptionalAsync(string relativeUrl, CancellationToken ct)
    {
        using var req = CreateRequest(HttpMethod.Get, relativeUrl);
        using var res = await SendAsync(req, ct);
        if (res.StatusCode == HttpStatusCode.NotFound) return null;
        await EnsureSuccessAsync(res, ct);
        return await res.Content.ReadAsByteArrayAsync(ct);
    }

    private async Task<T> SendJsonAsync<T>(HttpMethod method, string relativeUrl, object body, CancellationToken ct)
    {
        using var req = CreateRequest(method, relativeUrl);
        req.Content = JsonContent.Create(body, options: JsonOptions);
        using var res = await SendAsync(req, ct);
        await EnsureSuccessAsync(res, ct);
        var result = await ReadJsonAsync<T>(res, relativeUrl, ct);
        return result ?? throw new AccountsPortalApiException(502, "Accounts Portal returned an empty response.");
    }

    private static async Task<T?> ReadJsonAsync<T>(HttpResponseMessage res, string relativeUrl, CancellationToken ct)
    {
        var mediaType = res.Content.Headers.ContentType?.MediaType;
        if (!string.IsNullOrWhiteSpace(mediaType) &&
            !mediaType.Contains("json", StringComparison.OrdinalIgnoreCase))
        {
            throw new AccountsPortalApiException(
                502,
                $"Accounts Portal returned '{mediaType}' instead of JSON for '{relativeUrl}'. Ensure Accounts Portal API is rebuilt and up to date.");
        }

        try
        {
            return await res.Content.ReadFromJsonAsync<T>(JsonOptions, ct);
        }
        catch (JsonException)
        {
            throw new AccountsPortalApiException(
                502,
                $"Accounts Portal returned an unreadable JSON payload for '{relativeUrl}'.");
        }
    }

    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken ct)
    {
        try
        {
            return await _http.SendAsync(req, ct);
        }
        catch (HttpRequestException ex)
        {
            throw new AccountsPortalApiException(503, $"Accounts Portal service is unreachable: {ex.Message}");
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new AccountsPortalApiException(504, "Accounts Portal request timed out.");
        }
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage res, CancellationToken ct)
    {
        if (res.IsSuccessStatusCode) return;

        var raw = await res.Content.ReadAsStringAsync(ct);
        var message = $"Accounts Portal returned HTTP {(int)res.StatusCode}.";
        if (!string.IsNullOrWhiteSpace(raw))
        {
            try
            {
                using var doc = JsonDocument.Parse(raw);
                var root = doc.RootElement;
                if (root.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.String)
                    message = m.GetString() ?? message;
                else if (root.TryGetProperty("Message", out var pm) && pm.ValueKind == JsonValueKind.String)
                    message = pm.GetString() ?? message;
                else if (root.TryGetProperty("detail", out var d) && d.ValueKind == JsonValueKind.String)
                    message = d.GetString() ?? message;
                else if (root.TryGetProperty("title", out var t) && t.ValueKind == JsonValueKind.String)
                    message = t.GetString() ?? message;
            }
            catch
            {
                message = raw.Length > 300 ? raw[..300] : raw;
            }
        }

        throw new AccountsPortalApiException((int)res.StatusCode, message);
    }

    private static string BuildQuery(params (string Key, string? Value)[] items)
    {
        var parts = new List<string>();
        foreach (var (key, value) in items)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                parts.Add($"{Uri.EscapeDataString(key)}={Uri.EscapeDataString(value)}");
            }
        }
        return parts.Count == 0 ? string.Empty : "?" + string.Join("&", parts);
    }
}
