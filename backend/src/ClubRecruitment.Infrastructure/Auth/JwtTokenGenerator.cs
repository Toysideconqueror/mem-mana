using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Domain.Entities.Identity;

namespace ClubRecruitment.Infrastructure.Auth;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";
    public const string DevelopmentFallbackKey = "dev-only-clubpass-jwt-signing-key-change-in-production-32chars";
    public const int MinimumKeyByteLength = 32;

    public string Key { get; set; } = string.Empty;
    public string Issuer { get; set; } = "ClubPass";
    public string Audience { get; set; } = "ClubPass";
    public int ExpiryMinutes { get; set; } = 480;

    public static string ResolveKey(string? configuredKey, string? fallbackEnvKey, bool isDevelopment)
    {
        var candidate = !string.IsNullOrWhiteSpace(configuredKey)
            ? configuredKey.Trim()
            : !string.IsNullOrWhiteSpace(fallbackEnvKey)
                ? fallbackEnvKey.Trim()
                : isDevelopment
                    ? DevelopmentFallbackKey
                    : null;

        if (string.IsNullOrWhiteSpace(candidate) || Encoding.UTF8.GetByteCount(candidate) < MinimumKeyByteLength)
        {
            throw new InvalidOperationException(
                $"Jwt:Key (or JWT_SECRET) must be configured with at least {MinimumKeyByteLength} UTF-8 bytes outside Development.");
        }

        return candidate;
    }
}

public sealed class JwtTokenGenerator(JwtOptions options) : IJwtTokenGenerator
{
    private static readonly string EncodedHeader = Base64UrlEncode(
        Encoding.UTF8.GetBytes("""{"alg":"HS256","typ":"JWT"}"""));

    public string GenerateToken(User user)
    {
        ArgumentNullException.ThrowIfNull(user);

        if (string.IsNullOrWhiteSpace(options.Key) || Encoding.UTF8.GetByteCount(options.Key) < JwtOptions.MinimumKeyByteLength)
        {
            throw new InvalidOperationException($"JwtOptions.Key must be at least {JwtOptions.MinimumKeyByteLength} UTF-8 bytes.");
        }

        var now = DateTimeOffset.UtcNow;
        var payload = new Dictionary<string, object>
        {
            ["sub"] = user.Id.ToString(),
            ["email"] = user.Email,
            ["name"] = user.FullName,
            ["role"] = user.Role.ToString(),
            ["iss"] = options.Issuer,
            ["aud"] = options.Audience,
            ["iat"] = now.ToUnixTimeSeconds(),
            ["nbf"] = now.ToUnixTimeSeconds(),
            ["exp"] = now.AddMinutes(options.ExpiryMinutes).ToUnixTimeSeconds()
        };

        if (user.ClubId.HasValue)
        {
            payload["club_id"] = user.ClubId.Value.ToString();
        }

        var encodedPayload = Base64UrlEncode(JsonSerializer.SerializeToUtf8Bytes(payload));
        var signingInput = $"{EncodedHeader}.{encodedPayload}";

        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(options.Key));
        var signature = hmac.ComputeHash(Encoding.UTF8.GetBytes(signingInput));

        return $"{signingInput}.{Base64UrlEncode(signature)}";
    }

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
}
