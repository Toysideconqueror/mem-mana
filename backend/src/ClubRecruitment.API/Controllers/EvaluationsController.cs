using ClubRecruitment.Application.Interfaces.Services;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

[ApiController]
[Route("api/evaluations")]
public sealed class EvaluationsController : ControllerBase
{
    public EvaluationsController(IEvaluationService service)
    {
        ArgumentNullException.ThrowIfNull(service);
    }
}
