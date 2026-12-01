using System.Security.Cryptography;
using System.Text;
using ClubRecruitment.Application.Common.Exceptions;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Domain.Entities.Applications;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.Application.Common.Utilities;

public static class ApplicationTokenHelper
{
    public static string GenerateRawToken()
    {
        Span<byte> bytes = stackalloc byte[32];
        RandomNumberGenerator.Fill(bytes);
        return Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    public static string ComputeSha256Hex(string rawToken)
    {
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            throw new UnauthorizedException("Application lookup token is invalid or expired.", "INVALID_OR_EXPIRED_LOOKUP_TOKEN");
        }

        var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken.Trim()));
        return Convert.ToHexStringLower(hashBytes);
    }

    public static async Task<ApplicationAccessToken> VerifyAndResolveTokenAsync(
        IAppDbContext dbContext,
        string rawToken,
        CancellationToken cancellationToken = default)
    {
        var tokenHash = ComputeSha256Hex(rawToken);
        var utcNow = DateTime.UtcNow;

        var accessToken = await dbContext.ApplicationAccessTokens
            .Include(t => t.Application)
                .ThenInclude(a => a!.Campaign)
                    .ThenInclude(c => c!.Club)
            .FirstOrDefaultAsync(t => t.TokenHash == tokenHash, cancellationToken);

        if (accessToken is null
            || accessToken.RevokedAtUtc.HasValue
            || accessToken.ExpiresAtUtc <= utcNow
            || accessToken.Application is null)
        {
            throw new UnauthorizedException("Application lookup token is invalid or expired.", "INVALID_OR_EXPIRED_LOOKUP_TOKEN");
        }

        return accessToken;
    }
}
