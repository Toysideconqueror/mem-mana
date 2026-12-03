using ClubRecruitment.Application.DTOs.InterviewerAssignments;
using ClubRecruitment.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

[ApiController]
[Authorize]
[Route("api/interviewer-assignments")]
public sealed class InterviewerAssignmentsController : ControllerBase
{
    private readonly IInterviewerAssignmentService _service;

    public InterviewerAssignmentsController(IInterviewerAssignmentService service)
    {
        ArgumentNullException.ThrowIfNull(service);
        _service = service;
    }

    /// <summary>Assigns an interviewer of the campaign's club; returns 409 if their slots overlap in time.</summary>
    [HttpPost("~/api/interview-slots/{slotId:guid}/interviewers")]
    [Authorize(Roles = "Admin,ClubManager")]
    public async Task<ActionResult<AssignmentDto>> Assign(
        Guid slotId,
        [FromBody] AssignInterviewerRequest request,
        CancellationToken cancellationToken)
    {
        var assignment = await _service.AssignAsync(slotId, request, cancellationToken);
        return Created($"/api/interview-slots/{slotId}/interviewers/{assignment.InterviewerId}", assignment);
    }

    [HttpDelete("~/api/interview-slots/{slotId:guid}/interviewers/{interviewerId:guid}")]
    [Authorize(Roles = "Admin,ClubManager")]
    public async Task<IActionResult> Remove(Guid slotId, Guid interviewerId, CancellationToken cancellationToken)
    {
        await _service.RemoveAsync(slotId, interviewerId, cancellationToken);
        return NoContent();
    }

    /// <summary>The current interviewer's slots with the applicants actively booked in each.</summary>
    [HttpGet("mine")]
    [Authorize(Roles = "Interviewer")]
    public async Task<ActionResult<IReadOnlyList<AssignedSlotDto>>> ListMine(CancellationToken cancellationToken) =>
        Ok(await _service.ListMineAsync(cancellationToken));
}
