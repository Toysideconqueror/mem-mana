using System.Security.Claims;
using ClubRecruitment.Application.Common;
using ClubRecruitment.Application.Common.Interfaces;

namespace ClubRecruitment.API.Auth;

/// <summary>Reads the caller from the validated staff JWT of the current request.</summary>
public sealed class HttpCurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    public string? Email => httpContextAccessor.HttpContext?.User.FindFirstValue(JwtClaims.Email);
}
