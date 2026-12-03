using ClubPass.Api.Common;
using ClubPass.Api.Features.Staff;
using Microsoft.AspNetCore.Mvc;

namespace ClubPass.Api.Features.Dev;

/// <summary>
/// Development only (removed from the app in every other environment, see <see cref="DevOnlyControllers"/>):
/// signs in (creating the staff account if needed) any email so permission-checked APIs can be built and tested before
/// Google Sign-In (T5). Rights still come from the database on each request, never from this token.
/// </summary>
[ApiController]
[Route("api/dev")]
public sealed class DevController(StaffAccountService staffAccounts, ClubAccessService access) : ControllerBase
{
    [HttpPost("login")]
    public async Task<DevLoginResponse> Login(DevLoginRequest request)
    {
        var (user, token) = await staffAccounts.SignInAsync(request.Email, request.Name);
        return new DevLoginResponse(token.AccessToken, token.ExpiresAt, user.Email!, access.IsSystemAdmin(user.Email!));
    }
}
