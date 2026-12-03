using System.Security.Claims;
using ClubRecruitment.Domain.Enums;
using ClubRecruitment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.Infrastructure.Auth;

/// <summary>
/// Checks that the role and club baked into a validated JWT still match the user's current record.
/// Tokens live for hours, so without this check a user whose role or club was changed by an Admin
/// (or who was deleted) would keep the old permissions until the token expires.
/// </summary>
public sealed class TokenUserStateChecker(AppDbContext dbContext)
{
    public const string StaleTokenMessage = "The access token is outdated because the account changed; please sign in again.";

    private readonly AppDbContext _dbContext = dbContext;

    public async Task<bool> IsCurrentAsync(ClaimsPrincipal principal, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(principal);

        if (!Guid.TryParse(principal.FindFirst("sub")?.Value, out var userId)
            || !Enum.TryParse<UserRole>(principal.FindFirst("role")?.Value, ignoreCase: false, out var tokenRole)
            || !Enum.IsDefined(tokenRole))
        {
            return false;
        }

        Guid? tokenClubId = Guid.TryParse(principal.FindFirst("club_id")?.Value, out var clubId) ? clubId : null;

        var current = await _dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new { u.Role, u.ClubId })
            .SingleOrDefaultAsync(cancellationToken);

        return current is not null
            && current.Role == tokenRole
            && current.ClubId == tokenClubId;
    }
}
