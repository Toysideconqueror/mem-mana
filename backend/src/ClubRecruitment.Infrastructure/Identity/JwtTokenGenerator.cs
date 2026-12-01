using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using ClubRecruitment.Application.Common.Exceptions;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Domain.Entities.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace ClubRecruitment.Infrastructure.Identity;

public sealed class JwtTokenGenerator(IConfiguration configuration) : IJwtTokenGenerator
{
    public (string AccessToken, DateTime ExpiresAtUtc) GenerateStaffToken(AppUser user)
    {
        var secret = configuration["Jwt:Secret"];
        if (string.IsNullOrWhiteSpace(secret) || secret.Length < 32)
        {
            throw new BadRequestException(
                "JWT signing secret must be configured with at least 32 characters (Jwt__Secret).",
                "JWT_NOT_CONFIGURED");
        }

        var issuer = configuration["Jwt:Issuer"] ?? "ClubRecruitment.API";
        var audience = configuration["Jwt:Audience"] ?? "ClubRecruitment.Web";
        var expiryMinutes = int.TryParse(configuration["Jwt:ExpiryMinutes"], out var mins) && mins > 0 ? mins : 120;

        var expiresAtUtc = DateTime.UtcNow.AddMinutes(expiryMinutes);
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: expiresAtUtc,
            signingCredentials: credentials);

        var serialized = new JwtSecurityTokenHandler().WriteToken(token);
        return (serialized, expiresAtUtc);
    }
}
