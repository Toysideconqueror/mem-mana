using ClubRecruitment.Application.Interfaces.Services;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

[ApiController]
[Route("api/departments")]
public sealed class DepartmentsController : ControllerBase
{
    public DepartmentsController(IDepartmentService service)
    {
        ArgumentNullException.ThrowIfNull(service);
    }
}
