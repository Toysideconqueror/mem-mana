using ClubRecruitment.Application.DTOs.Slots;
using ClubRecruitment.Application.Services;
using ClubRecruitment.Domain.Entities.Slots;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

[ApiController]
[Authorize]
public sealed class InterviewSlotsController(InterviewSlotService slots) : ControllerBase
{
    [HttpGet("api/campaigns/{campaignId:guid}/slots")]
    public Task<List<SlotResponse>> List(Guid campaignId, [FromQuery] SlotStatus? status) =>
        slots.ListAsync(campaignId, status);

    [HttpPost("api/campaigns/{campaignId:guid}/slots")]
    [ProducesResponseType<SlotResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(Guid campaignId, SlotRequest request) =>
        StatusCode(StatusCodes.Status201Created, await slots.CreateAsync(campaignId, request));

    [HttpPut("api/slots/{slotId:guid}")]
    public Task<SlotResponse> Update(Guid slotId, SlotRequest request) => slots.UpdateAsync(slotId, request);

    [HttpPost("api/slots/{slotId:guid}/cancel")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Cancel(Guid slotId)
    {
        await slots.CancelAsync(slotId);
        return NoContent();
    }
}
