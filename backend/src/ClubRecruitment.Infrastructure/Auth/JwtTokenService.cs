using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using ClubRecruitment.Application.Common;
using ClubRecruitment.Application.Common.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace ClubRecruitment.Infrastructure.Auth;

public sealed class JwtOptions
{
    public required string Key { get; init; }
    public string Issuer { get; init; } = "ClubPass";
    public string Audience { get; init; } = "ClubPass";
    public int ExpiryMinutes { get; init; } = 60;

    public SymmetricSecurityKey SigningKey => new(Encoding.UTF8.GetBytes(Key));

    /// <summary>
    /// Jwt:Key must come from the environment. Development may run without one: a random key is made
    /// per process (tokens then stop working after a restart), so no key ever needs to be committed.
    /// </summary>
    public static JwtOptions From(IConfiguration configuration, IHostEnvironment environment)
    {
        var key = configuration["Jwt:Key"];
        if (string.IsNullOrWhiteSpace(key))
        {
            if (!environment.IsDevelopment())
            {
                throw new InvalidOperationException(
                    "Jwt:Key is required outside Development (env Jwt__Key, at least 32 bytes).");
            }

            key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        }

        if (Encoding.UTF8.GetByteCount(key) < 32)
        {
            throw new InvalidOperationException("Jwt:Key must be at least 32 bytes.");
        }

        return new JwtOptions
        {
            Key = key,
            Issuer = configuration["Jwt:Issuer"] ?? "ClubPass",
            Audience = configuration["Jwt:Audience"] ?? "ClubPass",
            ExpiryMinutes = configuration.GetValue("Jwt:ExpiryMinutes", 60)
        };
    }
}

/// <summary>
/// Issues short-lived staff JWTs. The token only identifies the person (email, name): rights are
/// checked against the database on every request by ClubAccessService.
/// </summary>
public sealed class JwtTokenService(JwtOptions options, TimeProvider timeProvider) : IJwtTokenService
{
    public IssuedToken Issue(Guid userId, string email, string? name)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var expiresAt = now.AddMinutes(options.ExpiryMinutes);
        var normalized = EmailAddress.Normalize(email);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, userId.ToString()),
            new(JwtClaims.Email, normalized),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N"))
        };
        if (!string.IsNullOrWhiteSpace(name))
        {
            claims.Add(new Claim(JwtClaims.Name, name.Trim()));
        }

        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = options.Issuer,
            Audience = options.Audience,
            Subject = new ClaimsIdentity(claims),
            NotBefore = now,
            IssuedAt = now,
            Expires = expiresAt,
            SigningCredentials = new SigningCredentials(options.SigningKey, SecurityAlgorithms.HmacSha256)
        });

        return new IssuedToken(token, expiresAt);
    }
}
