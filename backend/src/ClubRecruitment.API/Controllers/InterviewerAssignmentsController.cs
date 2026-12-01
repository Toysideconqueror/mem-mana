using ClubRecruitment.Application.DTOs.InterviewerAssignments;
using ClubRecruitment.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

[ApiController]
[Route("api/interviewer-assignments")]
[Authorize]
public sealed class InterviewerAssignmentsController(IInterviewerAssignmentService assignmentService) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<InterviewerAssignmentResponse>> AssignInterviewer(
        [FromBody] CreateInterviewerAssignmentRequest request,
        CancellationToken cancellationToken)
    {
        var result = await assignmentService.AssignInterviewerAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpPost("{assignmentId:guid}/revoke")]
    public async Task<IActionResult> RevokeAssignment(
        Guid assignmentId,
        CancellationToken cancellationToken)
    {
        await assignmentService.RevokeAssignmentAsync(assignmentId, cancellationToken);
        return NoContent();
    }

    [HttpGet("my-schedule")]
    public async Task<ActionResult<IReadOnlyList<InterviewerAssignmentResponse>>> GetMySchedule(
        CancellationToken cancellationToken)
    {
        var result = await assignmentService.GetMyScheduleAsync(cancellationToken);
        return Ok(result);
    }

    [HttpGet("slots/{slotId:guid}")]
    public async Task<ActionResult<IReadOnlyList<InterviewerAssignmentResponse>>> GetSlotAssignments(
        Guid slotId,
        CancellationToken cancellationToken)
    {
        var result = await assignmentService.GetSlotAssignmentsAsync(slotId, cancellationToken);
        return Ok(result);
    }
}
