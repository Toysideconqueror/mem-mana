using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubPass.Api.Features.Staff;

[ApiController]
[Authorize]
[Route("api/me")]
public sealed class MeController(StaffAccountService staffAccounts) : ControllerBase
{
    [HttpGet]
    public Task<MeResponse> Get() => staffAccounts.GetMeAsync();
}
