using ClubRecruitment.Application.Interfaces.Services;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

[ApiController]
[Route("api/applications")]
public sealed class ApplicationsController : ControllerBase
{
    public ApplicationsController(IApplicationService service)
    {
        ArgumentNullException.ThrowIfNull(service);
    }
}
