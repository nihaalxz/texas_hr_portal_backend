using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TexasHrPortal.Application.Interfaces;

namespace TexasHrPortal.Api.Controllers;

[ApiController]
[Route("api/hr/reports/salesmen")]
[Authorize(Policy = "RequireHrReader")]
public sealed class HrSalesmenReportController : ApiControllerBase
{
    private static readonly HashSet<string> SupportedServiceTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "flights",
        "hotels",
        "visa",
        "vfs",
        "holiday-packages",
        "transportation",
        "other-services",
        "leads",
        "receipts"
    };

    private readonly IAccountsPortalClient _accounts;

    public HrSalesmenReportController(IAccountsPortalClient accounts)
    {
        _accounts = accounts;
    }

    [HttpGet]
    public async Task<ActionResult<JsonElement>> GetSalesmenReport(
        [FromQuery] string? startDate = null,
        [FromQuery] string? endDate = null,
        CancellationToken ct = default)
        => Ok(await _accounts.GetSalesmenReportAsync(startDate, endDate, ct));

    [HttpGet("{salesmanId:long}/profit-records")]
    public async Task<ActionResult<JsonElement>> GetSalesmanProfitRecords(
        [FromRoute] long salesmanId,
        [FromQuery] string? startDate = null,
        [FromQuery] string? endDate = null,
        CancellationToken ct = default)
        => Ok(await _accounts.GetSalesmanProfitRecordsAsync(salesmanId, startDate, endDate, ct));

    [HttpGet("profit-adjustments")]
    public async Task<ActionResult<JsonElement>> GetProfitAdjustments(
        [FromQuery] long? salesmanId = null,
        CancellationToken ct = default)
        => Ok(await _accounts.GetSalesmanProfitAdjustmentsAsync(salesmanId, ct));

    [HttpGet("entries/{serviceType}")]
    public async Task<ActionResult<JsonElement>> GetSalesEntries(
        [FromRoute] string serviceType,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 500,
        [FromQuery] string? startDate = null,
        [FromQuery] string? endDate = null,
        CancellationToken ct = default)
    {
        if (!SupportedServiceTypes.Contains(serviceType))
        {
            return BadRequest(new { Message = $"Unsupported service type '{serviceType}'." });
        }

        return Ok(await _accounts.GetSalesEntriesByTypeAsync(serviceType, page, pageSize, startDate, endDate, ct));
    }

    [HttpGet("summary/pdf")]
    public async Task<IActionResult> GetSummaryPdf(
        [FromQuery] string? startDate = null,
        [FromQuery] string? endDate = null,
        CancellationToken ct = default)
    {
        var pdfBytes = await _accounts.GetSalesmenSummaryPdfAsync(startDate, endDate, ct);
        if (pdfBytes == null)
        {
            return NotFound(new { Message = "Salesmen summary PDF could not be generated." });
        }

        Response.Headers.Append("Content-Disposition", "inline; filename=\"SALESMEN-SUMMARY-REPORT.pdf\"");
        return File(pdfBytes, "application/pdf");
    }

    [HttpGet("{salesmanId:long}/detail/pdf")]
    public async Task<IActionResult> GetDetailPdf(
        [FromRoute] long salesmanId,
        [FromQuery] string? salesmanName = null,
        [FromQuery] string? startDate = null,
        [FromQuery] string? endDate = null,
        CancellationToken ct = default)
    {
        var pdfBytes = await _accounts.GetSalesmanDetailPdfAsync(salesmanId, salesmanName, startDate, endDate, ct);
        if (pdfBytes == null)
        {
            return NotFound(new { Message = $"Salesman detail PDF for #{salesmanId} not found." });
        }

        Response.Headers.Append("Content-Disposition", $"inline; filename=\"SALESMAN-DETAIL-{salesmanId}.pdf\"");
        return File(pdfBytes, "application/pdf");
    }
}
