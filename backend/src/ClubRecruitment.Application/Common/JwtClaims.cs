using System.Security.Claims;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.Application.Common;

public static class JwtClaims
{
    public const string Email = "email";
    public const string Name = "name";
}
