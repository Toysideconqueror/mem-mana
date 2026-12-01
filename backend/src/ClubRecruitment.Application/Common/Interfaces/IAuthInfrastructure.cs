using ClubRecruitment.Domain.Entities.Identity;

namespace ClubRecruitment.Application.Common.Interfaces;

public sealed record VerifiedGoogleUser(
    string Subject,
    string Email,
    bool EmailVerified,
    string FullName);

public interface IGoogleTokenVerifier
{
    Task<VerifiedGoogleUser> VerifyIdTokenAsync(string idToken, CancellationToken cancellationToken = default);
}

public interface IJwtTokenGenerator
{
    (string AccessToken, DateTime ExpiresAtUtc) GenerateStaffToken(AppUser user);
}
