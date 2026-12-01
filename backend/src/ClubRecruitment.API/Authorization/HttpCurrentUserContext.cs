using System.Security.Claims;
using ClubRecruitment.Application.Common.Interfaces;

namespace ClubRecruitment.API.Authorization;

public sealed class HttpCurrentUserContext(IHttpContextAccessor httpContextAccessor) : ICurrentUserContext
{
    public Guid? UserId
    {
        get
        {
            var rawId = httpContextAccessor.HttpContext?.User?.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? httpContextAccessor.HttpContext?.User?.FindFirstValue("sub");

            return Guid.TryParse(rawId, out var userId) ? userId : null;
        }
    }
}
