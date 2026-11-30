using ClubRecruitment.Application.Interfaces.Services;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

[ApiController]
[Route("api/screening")]
public sealed class ScreeningController : ControllerBase
{
    public ScreeningController(IScreeningService service)
    {
        ArgumentNullException.ThrowIfNull(service);
    }
}
