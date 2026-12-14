using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TexasHrPortal.Application.Interfaces;
using TexasHrPortal.Application.Services;
using TexasHrPortal.Contracts.Payroll;

namespace TexasHrPortal.Api.Controllers;

[ApiController]
[Route("api/hr")]
[Authorize(Policy = "RequireHrReader")]
public sealed class HrPayrollController : ApiControllerBase
{
    private readonly IHrPayrollFacadeService _facade;
    private readonly IAccountsPortalClient _accounts;

    public HrPayrollController(IHrPayrollFacadeService facade, IAccountsPortalClient accounts)
    {
        _facade = facade;
        _accounts = accounts;
    }

    [HttpGet("dashboard")]
    public async Task<ActionResult<HrDashboardResponse>> GetDashboard(CancellationToken ct = default)
        => Ok(await _facade.GetDashboardAsync(ct));

    [HttpGet("staff")]
    public async Task<ActionResult<List<HrStaffDirectoryItemResponse>>> GetStaffDirectory(
        [FromQuery] string? portalType = null,
        [FromQuery] string? profileStatus = null,
        [FromQuery] string? balanceState = null,
        [FromQuery] string? profileState = null,
        [FromQuery] string? search = null,
        CancellationToken ct = default)
        => Ok(await _facade.GetStaffDirectoryAsync(portalType, profileStatus, balanceState, profileState, search, ct));

    [HttpGet("staff/{profileId:long}/dossier")]
    public async Task<ActionResult<HrEmployeeDossierResponse>> GetEmployeeDossier(
        [FromRoute] long profileId,
        [FromQuery] int? month = null,
        [FromQuery] int? year = null,
        [FromQuery] string? type = null,
        CancellationToken ct = default)
    {
        var dossier = await _facade.GetEmployeeDossierAsync(profileId, month, year, type, ct);
        return dossier == null ? NotFound(new { Message = $"Salary profile #{profileId} not found." }) : Ok(dossier);
    }

    [HttpGet("profiles")]
    public async Task<ActionResult<List<SalaryProfileResponse>>> GetProfiles(
        [FromQuery] string? portalType = null,
        [FromQuery] string? status = null,
        CancellationToken ct = default)
        => Ok(await _accounts.GetSalaryProfilesAsync(portalType, status, ct));

    [HttpGet("profiles/{id:long}")]
    public async Task<ActionResult<SalaryProfileResponse>> GetProfileById([FromRoute] long id, CancellationToken ct = default)
    {
        var profile = await _accounts.GetSalaryProfileByIdAsync(id, ct);
        return profile == null ? NotFound(new { Message = $"Salary profile #{id} not found." }) : Ok(profile);
    }

    [HttpPost("profiles")]
    [Authorize(Policy = "RequireHrWriter")]
    public async Task<ActionResult<SalaryProfileResponse>> CreateProfile(
        [FromBody] CreateSalaryProfileRequest request,
        CancellationToken ct = default)
    {
        var created = await _accounts.CreateSalaryProfileAsync(request, ct);
        return CreatedAtAction(nameof(GetProfileById), new { id = created.Id }, created);
    }

    [HttpPut("profiles/{id:long}")]
    [Authorize(Policy = "RequireHrWriter")]
    public async Task<ActionResult<SalaryProfileResponse>> UpdateProfile(
        [FromRoute] long id,
        [FromBody] UpdateSalaryProfileRequest request,
        CancellationToken ct = default)
        => Ok(await _accounts.UpdateSalaryProfileAsync(id, request, GetCurrentUserId(), ct));

    [HttpPut("profiles/{id:long}/status")]
    [Authorize(Policy = "RequireHrWriter")]
    public async Task<ActionResult<SalaryProfileResponse>> UpdateProfileStatus(
        [FromRoute] long id,
        [FromBody] UpdateSalaryProfileStatusRequest request,
        CancellationToken ct = default)
        => Ok(await _accounts.UpdateSalaryProfileStatusAsync(id, request, GetCurrentUserId(), ct));

    [HttpGet("profiles/{id:long}/revisions")]
    public async Task<ActionResult<List<SalaryRevisionResponse>>> GetRevisions([FromRoute] long id, CancellationToken ct = default)
        => Ok(await _accounts.GetSalaryRevisionsAsync(id, ct));

    [HttpGet("wallets")]
    public async Task<ActionResult<StaffWalletsDashboardResponse>> GetWallets(
        [FromQuery] string? portalType = null,
        [FromQuery] string? status = "Active",
        CancellationToken ct = default)
        => Ok(await _accounts.GetStaffWalletsAsync(portalType, status, ct));

    [HttpGet("wallets/{profileId:long}/statement")]
    public async Task<ActionResult<StaffWalletStatementResponse>> GetWalletStatement(
        [FromRoute] long profileId,
        [FromQuery] int? month = null,
        [FromQuery] int? year = null,
        [FromQuery] string? type = null,
        CancellationToken ct = default)
    {
        var statement = await _accounts.GetStaffWalletStatementAsync(profileId, month, year, type, ct);
        return statement == null ? NotFound(new { Message = $"Salary profile #{profileId} not found." }) : Ok(statement);
    }

    [HttpPost("wallets/{profileId:long}/adjustments")]
    [Authorize(Policy = "RequireHrWriter")]
    public async Task<ActionResult<StaffWalletTransactionResponse>> RecordWalletAdjustment(
        [FromRoute] long profileId,
        [FromBody] WalletAdjustmentRequest request,
        CancellationToken ct = default)
        => Ok(await _accounts.RecordWalletAdjustmentAsync(profileId, request, GetCurrentUserId(), ct));

    [HttpGet("accruals/preview")]
    [Authorize(Policy = "RequireHrWriter")]
    public async Task<ActionResult<List<MonthlyAccrualPreviewItemResponse>>> PreviewAccruals(
        [FromQuery] int month,
        [FromQuery] int year,
        CancellationToken ct = default)
        => Ok(await _accounts.PreviewMonthlyAccrualAsync(month, year, ct));

    [HttpPost("accruals")]
    [Authorize(Policy = "RequireHrWriter")]
    public async Task<ActionResult<RunMonthlyAccrualResponse>> RunAccruals(
        [FromBody] RunMonthlyAccrualRequest request,
        CancellationToken ct = default)
        => Ok(await _accounts.RunMonthlyAccrualAsync(request, GetCurrentUserId(), ct));

    [HttpGet("payments")]
    public async Task<ActionResult<List<SalaryPaymentResponse>>> GetPayments(
        [FromQuery] string? status = null,
        [FromQuery] int? month = null,
        [FromQuery] int? year = null,
        [FromQuery] string? portalType = null,
        CancellationToken ct = default)
        => Ok(await _accounts.GetSalaryPaymentsAsync(status, month, year, portalType, ct));

    [HttpGet("payments/{id:long}")]
    public async Task<ActionResult<SalaryPaymentResponse>> GetPaymentById([FromRoute] long id, CancellationToken ct = default)
    {
        var payment = await _accounts.GetSalaryPaymentByIdAsync(id, ct);
        return payment == null ? NotFound(new { Message = $"Salary payment #{id} not found." }) : Ok(payment);
    }

    [HttpPost("payments")]
    [Authorize(Policy = "RequireHrWriter")]
    public async Task<ActionResult<SalaryPaymentResponse>> CreatePayment(
        [FromBody] CreateSalaryPaymentRequest request,
        CancellationToken ct = default)
    {
        // HR decides salary amount and date only; account assignment and final approval happen in Accounts Portal.
        var sanitized = request with
        {
            PaymentMethod = "Unassigned",
            CashAccountId = null,
            BankAccountId = null,
            Status = "PendingAccount"
        };
        var created = await _accounts.CreateSalaryPaymentAsync(sanitized, GetCurrentUserId(), ct);
        return CreatedAtAction(nameof(GetPaymentById), new { id = created.Id }, created);
    }

    [HttpPut("payments/{id:long}/status")]
    [Authorize(Policy = "RequireHrWriter")]
    public async Task<ActionResult<SalaryPaymentResponse>> UpdatePaymentStatus(
        [FromRoute] long id,
        [FromBody] UpdateSalaryPaymentStatusRequest request,
        CancellationToken ct = default)
    {
        if (!string.Equals(request.Status?.Trim(), "Cancelled", StringComparison.OrdinalIgnoreCase))
        {
            return BadRequest(new { Message = "HR Portal cannot approve or mark salary payouts as Paid. Accounts Portal approval is required." });
        }

        return Ok(await _accounts.UpdateSalaryPaymentStatusAsync(id, request, GetCurrentUserId(), ct));
    }

    [HttpGet("payment-sources")]
    [Authorize(Policy = "RequireHrWriter")]
    public async Task<ActionResult<PaymentSourcesResponse>> GetPaymentSources(CancellationToken ct = default)
        => Ok(await _accounts.GetPaymentSourcesAsync(ct));

    [HttpGet("documents/slip/{paymentId:long}/pdf")]
    public async Task<IActionResult> GetSalarySlipPdf([FromRoute] long paymentId, CancellationToken ct = default)
    {
        var pdfBytes = await _accounts.GetSalarySlipPdfAsync(paymentId, ct);
        if (pdfBytes == null) return NotFound(new { Message = $"Salary slip #{paymentId} not found." });
        Response.Headers.Append("Content-Disposition", $"inline; filename=\"SALARY-SLIP-{paymentId}.pdf\"");
        return File(pdfBytes, "application/pdf");
    }

    [HttpGet("documents/wallet/{profileId:long}/statement/pdf")]
    public async Task<IActionResult> GetWalletStatementPdf(
        [FromRoute] long profileId,
        [FromQuery] int? month = null,
        [FromQuery] int? year = null,
        [FromQuery] string? type = null,
        CancellationToken ct = default)
    {
        var pdfBytes = await _accounts.GetWalletStatementPdfAsync(profileId, month, year, type, ct);
        if (pdfBytes == null) return NotFound(new { Message = $"Wallet statement for profile #{profileId} not found." });
        Response.Headers.Append("Content-Disposition", $"inline; filename=\"WALLET-STATEMENT-{profileId}.pdf\"");
        return File(pdfBytes, "application/pdf");
    }
}
