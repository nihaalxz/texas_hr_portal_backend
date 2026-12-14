using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using TexasHrPortal.Application.Services;
using TexasHrPortal.Contracts.Leave;
using TexasHrPortal.Infrastructure.Options;

namespace TexasHrPortal.Api.Controllers;

[ApiController]
[Route("api/internal/leave-requests")]
[AllowAnonymous]
public sealed class InternalLeaveController : ApiControllerBase
{
    private readonly ILeaveRequestService _leaveService;
    private readonly SyncOptions _syncOptions;

    public InternalLeaveController(
        ILeaveRequestService leaveService,
        IOptions<SyncOptions> syncOptions)
    {
        _leaveService = leaveService;
        _syncOptions = syncOptions.Value;
    }

    [HttpGet]
    public async Task<ActionResult<List<LeaveRequestResponse>>> GetForStaff(
        [FromQuery] string portalType,
        [FromQuery] long portalUserId = 0,
        [FromQuery] string? staffEmail = null,
        [FromQuery] string? status = null,
        CancellationToken ct = default)
    {
        if (!IsAuthorizedSyncKey(Request, _syncOptions.ApiKey))
            return Unauthorized(new { Message = "Missing or invalid X-SYNC-KEY." });

        var list = await _leaveService.GetLeaveRequestsAsync(new LeaveFilterQuery(
            PortalType: portalType,
            PortalUserId: portalUserId > 0 ? portalUserId : null,
            StaffEmail: staffEmail,
            Status: status), ct);

        return Ok(list);
    }

    [HttpPost]
    [RequestSizeLimit(25 * 1024 * 1024)]
    public async Task<ActionResult<LeaveRequestResponse>> SubmitFromPortal(
        [FromForm] string portalType,
        [FromForm] long portalUserId,
        [FromForm] string staffName,
        [FromForm] string staffEmail,
        [FromForm] string leaveType,
        [FromForm] string durationType,
        [FromForm] string? halfDaySession,
        [FromForm] DateTime startDate,
        [FromForm] DateTime? endDate,
        [FromForm] decimal? totalDays,
        [FromForm] string description,
        [FromForm] List<IFormFile>? proofs,
        CancellationToken ct = default)
    {
        if (!IsAuthorizedSyncKey(Request, _syncOptions.ApiKey))
            return Unauthorized(new { Message = "Missing or invalid X-SYNC-KEY." });

        var created = await _leaveService.CreateLeaveRequestAsync(
            new CreateLeaveCommand(
                PortalType: portalType,
                PortalUserId: portalUserId,
                SalaryProfileId: null,
                StaffName: staffName,
                StaffEmail: staffEmail,
                EmployeeCode: null,
                LeaveType: leaveType,
                DurationType: durationType,
                HalfDaySession: halfDaySession,
                StartDate: startDate,
                EndDate: endDate,
                TotalDays: totalDays,
                Description: description,
                CreatedByUserId: portalUserId,
                CreatedByName: staffName,
                ApproveImmediately: false,
                DeductFromWallet: false),
            ToProofUploads(proofs),
            ct);

        return Ok(created);
    }

    [HttpPut("{id:long}/cancel")]
    public async Task<ActionResult<LeaveRequestResponse>> Cancel(
        [FromRoute] long id,
        [FromBody] CancelLeaveRequestInput input,
        CancellationToken ct = default)
    {
        if (!IsAuthorizedSyncKey(Request, _syncOptions.ApiKey))
            return Unauthorized(new { Message = "Missing or invalid X-SYNC-KEY." });

        var updated = await _leaveService.CancelByStaffAsync(id, input, ct);
        return updated == null ? NotFound(new { Message = $"Leave request #{id} not found." }) : Ok(updated);
    }

    [HttpGet("{id:long}/proofs/{proofId:long}")]
    public async Task<IActionResult> DownloadProof(
        [FromRoute] long id,
        [FromRoute] long proofId,
        CancellationToken ct = default)
    {
        if (!IsAuthorizedSyncKey(Request, _syncOptions.ApiKey))
            return Unauthorized(new { Message = "Missing or invalid X-SYNC-KEY." });

        var proof = await _leaveService.OpenProofAsync(id, proofId, ct);
        if (proof == null) return NotFound(new { Message = "Proof file not found." });

        Response.Headers.Append("Content-Disposition", $"inline; filename=\"{proof.Value.FileName}\"");
        return File(proof.Value.Stream, proof.Value.ContentType);
    }
}
