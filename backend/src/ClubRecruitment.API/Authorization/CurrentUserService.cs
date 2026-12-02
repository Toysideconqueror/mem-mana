using System.Security.Claims;
using ClubRecruitment.Application.Common.Exceptions;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Domain.Enums;

namespace ClubRecruitment.API.Authorization;

public sealed class CurrentUserService(IHttpContextAccessor httpContextAccessor) : ICurrentUserService
{
    private ClaimsPrincipal? Principal => httpContextAccessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;

    public Guid UserId
    {
        get
        {
            var raw = Principal?.FindFirstValue("sub")
                ?? Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!Guid.TryParse(raw, out var id))
            {
                throw new UnauthorizedException("User is not authenticated.");
            }

            return id;
        }
    }

    public UserRole Role
    {
        get
        {
            var raw = Principal?.FindFirstValue("role")
                ?? Principal?.FindFirstValue(ClaimTypes.Role);
            if (!Enum.TryParse<UserRole>(raw, ignoreCase: true, out var role) || !Enum.IsDefined(role))
            {
                throw new UnauthorizedException("User role claim is missing or invalid.");
            }

            return role;
        }
    }

    public Guid? ClubId
    {
        get
        {
            var raw = Principal?.FindFirstValue("club_id");
            return Guid.TryParse(raw, out var clubId) ? clubId : null;
        }
    }
}
