using ClubRecruitment.Application.Services;

namespace ClubRecruitment.Application.Common.Interfaces;

public sealed record IssuedToken(string AccessToken, DateTime ExpiresAt);

/// <summary>
/// Issues short-lived staff JWTs. The token only identifies the person (email, name): rights are
/// checked against the database on every request by ClubAccessService.
/// </summary>
public interface IJwtTokenService
{
    IssuedToken Issue(Guid userId, string email, string? name);
}
