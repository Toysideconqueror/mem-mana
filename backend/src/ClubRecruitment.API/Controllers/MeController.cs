using ClubRecruitment.Application.DTOs.Staff;
using ClubRecruitment.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

[ApiController]
[Authorize]
[Route("api/me")]
public sealed class MeController(StaffAccountService staffAccounts) : ControllerBase
{
    [HttpGet]
    public Task<MeResponse> Get() => staffAccounts.GetMeAsync();
}
