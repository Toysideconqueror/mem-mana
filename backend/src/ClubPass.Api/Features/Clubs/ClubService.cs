using ClubPass.Api.Common;
using ClubPass.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ClubPass.Api.Features.Clubs;

public sealed class ClubService(AppDbContext db)
{
    public const string ClubNotFound = "CLUB_NOT_FOUND";

    public Task<List<PublicClubResponse>> ListPublicAsync(CancellationToken cancellationToken) =>
        db.Clubs.AsNoTracking()
            .Where(club => club.IsActive)
            .OrderBy(club => club.Name)
            .Select(club => new PublicClubResponse(club.Id, club.Slug, club.Name, club.Description, club.LogoUrl))
            .ToListAsync(cancellationToken);

    public async Task<PublicClubResponse> GetPublicAsync(string slug, CancellationToken cancellationToken)
    {
        var normalized = slug.Trim().ToLowerInvariant();
        return await db.Clubs.AsNoTracking()
                   .Where(club => club.IsActive && club.Slug == normalized)
                   .Select(club => new PublicClubResponse(club.Id, club.Slug, club.Name, club.Description, club.LogoUrl))
                   .FirstOrDefaultAsync(cancellationToken)
               ?? throw ApiException.NotFound(ClubNotFound, "Không tìm thấy câu lạc bộ.");
    }
}
