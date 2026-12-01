using ClubRecruitment.Application.DTOs.InterviewSlots;
using ClubRecruitment.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

[ApiController]
[Route("api/interview-slots")]
public sealed class InterviewSlotsController(IInterviewSlotService interviewSlotService) : ControllerBase
{
    [HttpPost]
    [Authorize]
    public async Task<ActionResult<InterviewSlotResponse>> CreateSlot(
        [FromBody] CreateInterviewSlotRequest request,
        CancellationToken cancellationToken)
    {
        var result = await interviewSlotService.CreateSlotAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpPut("{slotId:guid}")]
    [Authorize]
    public async Task<ActionResult<InterviewSlotResponse>> UpdateSlot(
        Guid slotId,
        [FromBody] UpdateInterviewSlotRequest request,
        CancellationToken cancellationToken)
    {
        var result = await interviewSlotService.UpdateSlotAsync(slotId, request, cancellationToken);
        return Ok(result);
    }

    [HttpPost("{slotId:guid}/cancel")]
    [Authorize]
    public async Task<ActionResult<InterviewSlotResponse>> CancelSlot(
        Guid slotId,
        CancellationToken cancellationToken)
    {
        var result = await interviewSlotService.CancelSlotAsync(slotId, cancellationToken);
        return Ok(result);
    }

    [HttpGet("campaigns/{campaignId:guid}")]
    [Authorize]
    public async Task<ActionResult<IReadOnlyList<InterviewSlotResponse>>> GetCampaignSlots(
        Guid campaignId,
        CancellationToken cancellationToken)
    {
        var result = await interviewSlotService.GetCampaignSlotsAsync(campaignId, cancellationToken);
        return Ok(result);
    }

    [HttpGet("available")]
    [AllowAnonymous]
    public async Task<ActionResult<IReadOnlyList<AvailableSlotForApplicantResponse>>> GetAvailableSlots(
        [FromHeader(Name = "X-Application-Token")] string token,
        CancellationToken cancellationToken)
    {
        var result = await interviewSlotService.GetAvailableSlotsByTokenAsync(token, cancellationToken);
        return Ok(result);
    }
}
