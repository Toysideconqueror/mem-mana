using ClubPass.Api.Common;
using ClubPass.Api.Infrastructure.Auth;
using Microsoft.AspNetCore.Mvc;

namespace ClubPass.Api.Features.Dev;

/// <summary>
/// Development only (removed from the app in every other environment, see <see cref="DevOnlyControllers"/>):
/// issues a staff JWT for any email so permission-checked APIs can be built and tested before
/// Google Sign-In (T5). Rights still come from the database on each request, never from this token.
/// </summary>
[ApiController]
[Route("api/dev")]
public sealed class DevController(JwtTokenService tokens, ClubAccessService access) : ControllerBase
{
    [HttpPost("login")]
    public DevLoginResponse Login(DevLoginRequest request)
    {
        var email = EmailAddress.Normalize(request.Email);
        var token = tokens.Issue(email, request.Name);
        return new DevLoginResponse(token.AccessToken, token.ExpiresAt, email, access.IsSystemAdmin(email));
    }
}
