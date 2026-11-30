using ClubRecruitment.Application.Interfaces.Services;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

[ApiController]
[Route("api/access-control")]
public sealed class AccessControlController : ControllerBase
{
    public AccessControlController(IAccessControlService service)
    {
        ArgumentNullException.ThrowIfNull(service);
    }
}
