using ClubRecruitment.Application.Common.Exceptions;
using ClubRecruitment.Application.Common.Interfaces;
using Google.Apis.Auth;
using Microsoft.Extensions.Configuration;

namespace ClubRecruitment.Infrastructure.Identity;

public sealed class GoogleAuthTokenVerifier(IConfiguration configuration) : IGoogleTokenVerifier
{
    public async Task<VerifiedGoogleUser> VerifyIdTokenAsync(string idToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(idToken))
        {
            throw new BadRequestException("Google ID token is required.", "GOOGLE_TOKEN_REQUIRED");
        }

        var clientId = configuration["Google:ClientId"];
        if (string.IsNullOrWhiteSpace(clientId) || clientId.StartsWith("YOUR_", StringComparison.OrdinalIgnoreCase))
        {
            throw new BadRequestException(
                "Google OAuth ClientId is not configured. Set Google__ClientId in environment variables.",
                "GOOGLE_AUTH_NOT_CONFIGURED");
        }

        try
        {
            var settings = new GoogleJsonWebSignature.ValidationSettings
            {
                Audience = [clientId]
            };

            var payload = await GoogleJsonWebSignature.ValidateAsync(idToken, settings);
            return new VerifiedGoogleUser(
                payload.Subject,
                payload.Email,
                payload.EmailVerified,
                string.IsNullOrWhiteSpace(payload.Name) ? payload.Email : payload.Name);
        }
        catch (InvalidJwtException)
        {
            throw new UnauthorizedException("Invalid or expired Google ID token.", "INVALID_GOOGLE_TOKEN");
        }
    }
}
