using ClubRecruitment.Application.Common;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.Clubs;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.Application.Services;

public sealed class ClubService(IAppDbContext db)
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
