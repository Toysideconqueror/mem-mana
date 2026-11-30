using ClubRecruitment.Application.Interfaces.Services;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

[ApiController]
[Route("api/profile")]
public sealed class ProfileController : ControllerBase
{
    public ProfileController(IProfileService service)
    {
        ArgumentNullException.ThrowIfNull(service);
    }
}
