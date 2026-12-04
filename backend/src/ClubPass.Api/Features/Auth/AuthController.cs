using Microsoft.AspNetCore.Mvc;

namespace ClubPass.Api.Features.Auth;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(AuthService auth) : ControllerBase
{
    /// <summary>Exchanges a Google ID token for a staff JWT (only for Gmail addresses granted access).</summary>
    /// <summary>
    /// Exchanges a prepared staff account's user name and password for a staff JWT. Five wrong passwords in a
    /// row lock the account for 5 minutes.
    /// </summary>
    [HttpPost("login")]
    public Task<SignInResponse> Login(PasswordSignInRequest request) => auth.SignInWithPasswordAsync(request.Username, request.Password);

    [HttpPost("google")]
    public Task<SignInResponse> Google(GoogleSignInRequest request) => auth.SignInWithGoogleAsync(request.IdToken);
}
