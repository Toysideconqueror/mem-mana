using ClubRecruitment.Application.Interfaces.Services;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

[ApiController]
[Route("api/application-forms")]
public sealed class ApplicationFormsController : ControllerBase
{
    public ApplicationFormsController(IApplicationFormService service)
    {
        ArgumentNullException.ThrowIfNull(service);
    }
}
