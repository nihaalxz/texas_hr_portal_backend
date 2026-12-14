using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TexasHrPortal.Application.Services;
using TexasHrPortal.Contracts.Reminders;

namespace TexasHrPortal.Api.Controllers;

[ApiController]
[Route("api/hr/staff-reminders")]
[Authorize(Policy = "RequireHrReader")]
public sealed class HrStaffRemindersController : ApiControllerBase
{
    private readonly IStaffReminderService _reminderService;

    public HrStaffRemindersController(IStaffReminderService reminderService)
    {
        _reminderService = reminderService;
    }

    [HttpGet]
    public async Task<ActionResult<List<StaffReminderResponse>>> GetAll(
        [FromQuery] string? portalType = null,
        [FromQuery] string? category = null,
        [FromQuery] string? frequency = null,
        [FromQuery] bool? isActive = null,
        [FromQuery] string? search = null,
        CancellationToken ct = default)
        => Ok(await _reminderService.GetAllRemindersAsync(
            new ReminderFilterQuery(portalType, category, frequency, isActive, search), ct: ct));

    [HttpGet("{id:long}")]
    public async Task<ActionResult<StaffReminderResponse>> GetById([FromRoute] long id, CancellationToken ct = default)
    {
        var item = await _reminderService.GetByIdAsync(id, ct: ct);
        return item == null ? NotFound(new { Message = $"Reminder #{id} not found." }) : Ok(item);
    }

    [HttpPost]
    [Authorize(Policy = "RequireHrWriter")]
    public async Task<ActionResult<StaffReminderResponse>> Create(
        [FromBody] CreateStaffReminderInput input,
        CancellationToken ct = default)
    {
        var created = await _reminderService.CreateAsync(input, GetCurrentUserId(), GetCurrentUserName(), ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:long}")]
    [Authorize(Policy = "RequireHrWriter")]
    public async Task<ActionResult<StaffReminderResponse>> Update(
        [FromRoute] long id,
        [FromBody] UpdateStaffReminderInput input,
        CancellationToken ct = default)
    {
        var updated = await _reminderService.UpdateAsync(id, input, ct);
        return updated == null ? NotFound(new { Message = $"Reminder #{id} not found." }) : Ok(updated);
    }

    [HttpPut("{id:long}/active")]
    [Authorize(Policy = "RequireHrWriter")]
    public async Task<ActionResult<StaffReminderResponse>> SetActive(
        [FromRoute] long id,
        [FromBody] SetReminderActiveRequest request,
        CancellationToken ct = default)
    {
        var updated = await _reminderService.SetActiveAsync(id, request.IsActive, ct);
        return updated == null ? NotFound(new { Message = $"Reminder #{id} not found." }) : Ok(updated);
    }

    [HttpDelete("{id:long}")]
    [Authorize(Policy = "RequireHrWriter")]
    public async Task<IActionResult> Delete([FromRoute] long id, CancellationToken ct = default)
    {
        var deleted = await _reminderService.DeleteAsync(id, ct);
        return deleted ? NoContent() : NotFound(new { Message = $"Reminder #{id} not found." });
    }

    [HttpPost("{id:long}/complete")]
    [Authorize(Policy = "RequireHrWriter")]
    public async Task<ActionResult<StaffReminderResponse>> MarkCompleted(
        [FromRoute] long id,
        [FromBody] CompleteStaffReminderInput input,
        CancellationToken ct = default)
    {
        var updated = await _reminderService.MarkCompletedAsync(id, input, GetCurrentUserId(), GetCurrentUserName(), ct: ct);
        return updated == null ? NotFound(new { Message = $"Reminder #{id} not found." }) : Ok(updated);
    }

    [HttpPost("{id:long}/reopen")]
    [Authorize(Policy = "RequireHrWriter")]
    public async Task<ActionResult<StaffReminderResponse>> Reopen(
        [FromRoute] long id,
        [FromBody] ReopenStaffReminderInput input,
        CancellationToken ct = default)
    {
        var updated = await _reminderService.ReopenAsync(id, input, ct: ct);
        return updated == null ? NotFound(new { Message = $"Reminder #{id} not found." }) : Ok(updated);
    }

    public sealed record SetReminderActiveRequest(bool IsActive);
}
