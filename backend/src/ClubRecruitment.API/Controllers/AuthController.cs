using ClubRecruitment.Application.DTOs.Auth;
using ClubRecruitment.Application.Services;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(AuthService auth) : ControllerBase
{
    /// <summary>Exchanges a Google ID token for a staff JWT (only for Gmail addresses granted access).</summary>
    [HttpPost("google")]
    public Task<SignInResponse> Google(GoogleSignInRequest request) => auth.SignInWithGoogleAsync(request.IdToken);
}
