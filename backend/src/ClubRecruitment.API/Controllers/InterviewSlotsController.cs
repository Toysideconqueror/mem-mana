using ClubRecruitment.Application.DTOs.InterviewSlots;
using ClubRecruitment.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

[ApiController]
[Authorize]
[Route("api/interview-slots")]
public sealed class InterviewSlotsController : ControllerBase
{
    private readonly IInterviewSlotService _service;

    public InterviewSlotsController(IInterviewSlotService service)
    {
        ArgumentNullException.ThrowIfNull(service);
        _service = service;
    }

    /// <summary>Slots of a campaign (optionally one round) with AvailableSeats and assigned interviewer names.</summary>
    [HttpGet("~/api/campaigns/{campaignId:guid}/interview-slots")]
    public async Task<ActionResult<IReadOnlyList<InterviewSlotDto>>> ListByCampaign(
        Guid campaignId,
        [FromQuery] int? roundNumber,
        CancellationToken cancellationToken) =>
        Ok(await _service.ListByCampaignAsync(campaignId, roundNumber, cancellationToken));

    [HttpPost("~/api/campaigns/{campaignId:guid}/interview-slots")]
    [Authorize(Roles = "Admin,ClubManager")]
    public async Task<ActionResult<InterviewSlotDto>> Create(
        Guid campaignId,
        [FromBody] CreateInterviewSlotRequest request,
        CancellationToken cancellationToken)
    {
        var slot = await _service.CreateAsync(campaignId, request, cancellationToken);
        return Created($"/api/campaigns/{campaignId}/interview-slots", slot);
    }

    /// <summary>Deletes an empty slot; returns 409 if it has bookings or evaluations.</summary>
    [HttpDelete("{slotId:guid}")]
    [Authorize(Roles = "Admin,ClubManager")]
    public async Task<IActionResult> Delete(Guid slotId, CancellationToken cancellationToken)
    {
        await _service.DeleteAsync(slotId, cancellationToken);
        return NoContent();
    }
}
