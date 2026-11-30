using ClubRecruitment.Application.Interfaces.Services;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

[ApiController]
[Route("api/interviewer-assignments")]
public sealed class InterviewerAssignmentsController : ControllerBase
{
    public InterviewerAssignmentsController(IInterviewerAssignmentService service)
    {
        ArgumentNullException.ThrowIfNull(service);
    }
}
