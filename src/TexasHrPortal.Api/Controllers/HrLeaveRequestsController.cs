using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using TexasHrPortal.Application.Services;
using TexasHrPortal.Contracts.Leave;

namespace TexasHrPortal.Api.Controllers;

[ApiController]
[Route("api/hr/leave-requests")]
[Authorize(Policy = "RequireHrReader")]
public sealed class HrLeaveRequestsController : ApiControllerBase
{
    private readonly ILeaveRequestService _leaveService;

    public HrLeaveRequestsController(ILeaveRequestService leaveService)
    {
        _leaveService = leaveService;
    }

    [HttpGet]
    public async Task<ActionResult<List<LeaveRequestResponse>>> GetAll(
        [FromQuery] string? portalType = null,
        [FromQuery] string? leaveType = null,
        [FromQuery] string? durationType = null,
        [FromQuery] string? status = null,
        [FromQuery] string? search = null,
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null,
        CancellationToken ct = default)
        => Ok(await _leaveService.GetLeaveRequestsAsync(
            new LeaveFilterQuery(portalType, null, null, leaveType, durationType, status, search, fromDate, toDate), ct));

    [HttpGet("{id:long}")]
    public async Task<ActionResult<LeaveRequestResponse>> GetById([FromRoute] long id, CancellationToken ct = default)
    {
        var item = await _leaveService.GetByIdAsync(id, ct);
        return item == null ? NotFound(new { Message = $"Leave request #{id} not found." }) : Ok(item);
    }

    [HttpPost]
    [Authorize(Policy = "RequireHrWriter")]
    [RequestSizeLimit(25 * 1024 * 1024)]
    public async Task<ActionResult<LeaveRequestResponse>> CreateByHr(
        [FromForm] string portalType,
        [FromForm] long portalUserId,
        [FromForm] long? salaryProfileId,
        [FromForm] string staffName,
        [FromForm] string staffEmail,
        [FromForm] string? employeeCode,
        [FromForm] string leaveType,
        [FromForm] string durationType,
        [FromForm] string? halfDaySession,
        [FromForm] DateTime startDate,
        [FromForm] DateTime? endDate,
        [FromForm] decimal? totalDays,
        [FromForm] string description,
        [FromForm] bool approveImmediately = false,
        [FromForm] bool deductFromWallet = false,
        [FromForm] string? walletAdjustmentType = "Deduction",
        [FromForm] decimal walletImpactAmount = 0m,
        [FromForm] string? walletRemarks = null,
        [FromForm] List<IFormFile>? proofs = null,
        CancellationToken ct = default)
    {
        var created = await _leaveService.CreateLeaveRequestAsync(
            new CreateLeaveCommand(
                PortalType: portalType,
                PortalUserId: portalUserId,
                SalaryProfileId: salaryProfileId,
                StaffName: staffName,
                StaffEmail: staffEmail,
                EmployeeCode: employeeCode,
                LeaveType: leaveType,
                DurationType: durationType,
                HalfDaySession: halfDaySession,
                StartDate: startDate,
                EndDate: endDate,
                TotalDays: totalDays,
                Description: description,
                CreatedByUserId: GetCurrentUserId(),
                CreatedByName: GetCurrentUserName(),
                ApproveImmediately: approveImmediately,
                DeductFromWallet: deductFromWallet,
                WalletAdjustmentType: walletAdjustmentType,
                WalletImpactAmount: walletImpactAmount,
                WalletRemarks: walletRemarks),
            ToProofUploads(proofs),
            ct);

        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:long}/status")]
    [Authorize(Policy = "RequireHrWriter")]
    public async Task<ActionResult<LeaveRequestResponse>> Review(
        [FromRoute] long id,
        [FromBody] ReviewLeaveRequestInput input,
        CancellationToken ct = default)
    {
        var updated = await _leaveService.ReviewLeaveRequestAsync(id, input, GetCurrentUserId(), GetCurrentUserName(), ct);
        return updated == null ? NotFound(new { Message = $"Leave request #{id} not found." }) : Ok(updated);
    }

    [HttpPost("{id:long}/wallet-post")]
    [Authorize(Policy = "RequireHrWriter")]
    public async Task<ActionResult<LeaveRequestResponse>> PostWalletImpact(
        [FromRoute] long id,
        [FromBody] PostLeaveWalletImpactInput input,
        CancellationToken ct = default)
    {
        var updated = await _leaveService.PostWalletImpactAsync(id, input, GetCurrentUserId(), ct);
        return updated == null ? NotFound(new { Message = $"Leave request #{id} not found." }) : Ok(updated);
    }

    [HttpPost("{id:long}/proofs")]
    [Authorize(Policy = "RequireHrWriter")]
    [RequestSizeLimit(25 * 1024 * 1024)]
    public async Task<ActionResult<LeaveRequestResponse>> UploadProofs(
        [FromRoute] long id,
        [FromForm] List<IFormFile> proofs,
        CancellationToken ct = default)
    {
        var updated = await _leaveService.AddProofsAsync(id, ToProofUploads(proofs), ct);
        return updated == null ? NotFound(new { Message = $"Leave request #{id} not found." }) : Ok(updated);
    }

    [HttpGet("{id:long}/proofs/{proofId:long}")]
    public async Task<IActionResult> ViewProof(
        [FromRoute] long id,
        [FromRoute] long proofId,
        CancellationToken ct = default)
    {
        var proof = await _leaveService.OpenProofAsync(id, proofId, ct);
        if (proof == null) return NotFound(new { Message = "Proof file not found." });

        Response.Headers.Append("Content-Disposition", $"inline; filename=\"{proof.Value.FileName}\"");
        return File(proof.Value.Stream, proof.Value.ContentType);
    }
}
