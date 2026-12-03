using ClubRecruitment.Application.DTOs.Assignments;
using ClubRecruitment.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

[ApiController]
[Authorize]
public sealed class InterviewAssignmentsController(InterviewAssignmentService assignments) : ControllerBase
{
    [HttpGet("api/slots/{slotId:guid}/assignments")]
    public Task<List<AssignmentResponse>> ListForSlot(Guid slotId) => assignments.ListForSlotAsync(slotId);

    [HttpPost("api/slots/{slotId:guid}/assignments")]
    [ProducesResponseType<AssignmentResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Assign(Guid slotId, AssignInterviewerRequest request) =>
        StatusCode(StatusCodes.Status201Created, await assignments.AssignAsync(slotId, request));

    [HttpPost("api/assignments/{assignmentId:guid}/cancel")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Cancel(Guid assignmentId)
    {
        await assignments.CancelAsync(assignmentId);
        return NoContent();
    }

    [HttpGet("api/me/schedule")]
    public Task<List<ScheduleItemResponse>> MySchedule([FromQuery] DateTime? from, [FromQuery] DateTime? to) =>
        assignments.GetMyScheduleAsync(from, to);
}
