namespace ClubRecruitment.Application.Common.Interfaces;

/// <summary>A Google identity proven by a verified ID token.</summary>
public sealed record GoogleIdentity(string Subject, string Email, bool EmailVerified, string? Name);

/// <summary>Verifies a Google ID token from Google Identity Services (separate so tests can fake Google).</summary>
public interface IGoogleTokenVerifier
{
    /// <summary>The identity, or null when the token is invalid, expired or issued for another client.</summary>
    Task<GoogleIdentity?> VerifyAsync(string idToken);
}
