using ClubRecruitment.Application.Interfaces.Services;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

[ApiController]
[Route("api/interview-slots")]
public sealed class InterviewSlotsController : ControllerBase
{
    public InterviewSlotsController(IInterviewSlotService service)
    {
        ArgumentNullException.ThrowIfNull(service);
    }
}
