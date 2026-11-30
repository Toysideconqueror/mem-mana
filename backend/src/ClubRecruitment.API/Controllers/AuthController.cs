using ClubRecruitment.Application.Interfaces.Services;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController : ControllerBase
{
    public AuthController(IAuthService service)
    {
        ArgumentNullException.ThrowIfNull(service);
    }
}
