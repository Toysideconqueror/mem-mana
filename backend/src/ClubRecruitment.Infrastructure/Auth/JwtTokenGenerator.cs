using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Domain.Entities.Identity;
using Microsoft.IdentityModel.Tokens;

namespace ClubRecruitment.Infrastructure.Auth;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";
    public string Key { get; set; } = string.Empty;
    public string Issuer { get; set; } = "ClubPass";
    public string Audience { get; set; } = "ClubPass";
    public int ExpiryMinutes { get; set; } = 480;
}

public sealed class JwtTokenGenerator(JwtOptions options) : IJwtTokenGenerator
{
    public string GenerateToken(User user)
    {
        ArgumentNullException.ThrowIfNull(user);

        var keyBytes = Encoding.UTF8.GetBytes(options.Key);
        var signingKey = new SymmetricSecurityKey(keyBytes);
        var credentials = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email),
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Role, user.Role.ToString()),
            new("role", user.Role.ToString())
        };

        if (user.ClubId.HasValue)
        {
            claims.Add(new Claim("club_id", user.ClubId.Value.ToString()));
        }

        var token = new JwtSecurityToken(
            issuer: options.Issuer,
            audience: options.Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(options.ExpiryMinutes),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
