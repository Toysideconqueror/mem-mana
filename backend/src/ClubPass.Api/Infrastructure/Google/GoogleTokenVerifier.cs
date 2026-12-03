using Google.Apis.Auth;

namespace ClubPass.Api.Infrastructure.Google;

/// <summary>A Google identity proven by a verified ID token.</summary>
public sealed record GoogleIdentity(string Subject, string Email, bool EmailVerified, string? Name);

/// <summary>Verifies a Google ID token from Google Identity Services (separate so tests can fake Google).</summary>
public interface IGoogleTokenVerifier
{
    /// <summary>The identity, or null when the token is invalid, expired or issued for another client.</summary>
    Task<GoogleIdentity?> VerifyAsync(string idToken);
}

/// <summary>
/// Checks the token's signature against Google's keys, the issuer, expiry and that its audience is our
/// OAuth client id (Google:ClientId). Only the openid/email/profile claims are read.
/// </summary>
public sealed class GoogleTokenVerifier(IConfiguration configuration, ILogger<GoogleTokenVerifier> logger) : IGoogleTokenVerifier
{
    public async Task<GoogleIdentity?> VerifyAsync(string idToken)
    {
        var clientId = configuration["Google:ClientId"];
        if (string.IsNullOrWhiteSpace(clientId))
        {
            throw new InvalidOperationException("Google:ClientId is not configured.");
        }

        try
        {
            var payload = await GoogleJsonWebSignature.ValidateAsync(idToken,
                new GoogleJsonWebSignature.ValidationSettings { Audience = [clientId] });
            return new GoogleIdentity(payload.Subject, payload.Email, payload.EmailVerified, payload.Name);
        }
        catch (InvalidJwtException ex)
        {
            // The token itself is never logged.
            logger.LogInformation("Rejected Google ID token: {Reason}", ex.Message);
            return null;
        }
    }
}
