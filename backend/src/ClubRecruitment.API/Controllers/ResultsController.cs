using ClubRecruitment.Application.Interfaces.Services;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

[ApiController]
[Route("api/results")]
public sealed class ResultsController : ControllerBase
{
    public ResultsController(IResultService service)
    {
        ArgumentNullException.ThrowIfNull(service);
    }
}
