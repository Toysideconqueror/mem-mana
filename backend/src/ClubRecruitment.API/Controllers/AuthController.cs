using ClubRecruitment.Application.DTOs.Auth;
using ClubRecruitment.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(IAuthService authService) : ControllerBase
{
    [HttpPost("google")]
    [AllowAnonymous]
    public async Task<ActionResult<GoogleLoginResponse>> LoginWithGoogle(
        [FromBody] GoogleLoginRequest request,
        CancellationToken cancellationToken)
    {
        var response = await authService.LoginWithGoogleAsync(request, cancellationToken);
        return Ok(response);
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<CurrentStaffResponse>> GetMe(CancellationToken cancellationToken)
    {
        var currentStaff = await authService.GetCurrentUserAsync(cancellationToken);
        return Ok(currentStaff);
    }
}
