using ClubPass.Api.Features.Campaigns;
using ClubPass.Api.Features.Clubs;
using Microsoft.EntityFrameworkCore;

namespace ClubPass.Api.Infrastructure.Persistence;

/// <summary>
/// Demo data, kept out of migrations so production never gets it by accident. Runs on startup only
/// when Seed:DemoData is true (default in Development; on Render only when env Seed__DemoData=true).
/// Idempotent: each row is added only if its slug/id is not there yet, so restarts never duplicate it.
/// </summary>
public static class DemoDataSeeder
{
    public static readonly Guid MediaClubId = Guid.Parse("11111111-1111-1111-1111-111111111101");
    public static readonly Guid CodingClubId = Guid.Parse("11111111-1111-1111-1111-111111111102");
    public static readonly Guid OpenCampaignId = Guid.Parse("22222222-2222-2222-2222-222222222201");

    public const string MediaClubSlug = "clb-truyen-thong";

    public static async Task SeedAsync(AppDbContext db, TimeProvider timeProvider, CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;

        await SeedClubsAsync(db, timeProvider, cancellationToken);

        if (!await db.RecruitmentCampaigns.AnyAsync(campaign => campaign.Id == OpenCampaignId, cancellationToken))
        {
            var mediaClubId = await db.Clubs.Where(club => club.Slug == MediaClubSlug)
                .Select(club => club.Id).SingleAsync(cancellationToken);

            // One published campaign open from yesterday for 60 days, with both rounds.
            db.RecruitmentCampaigns.Add(new RecruitmentCampaign
            {
                Id = OpenCampaignId,
                ClubId = mediaClubId,
                Title = "Tuyển thành viên CLB Truyền thông",
                Description = "Vòng 1 xét hồ sơ, vòng 2 phỏng vấn.",
                Status = CampaignStatus.Published,
                OpenAt = now.Date.AddDays(-1),
                CloseAt = now.Date.AddDays(60),
                CreatedAt = now,
                UpdatedAt = now,
                Rounds =
                [
                    new CampaignRound { Id = Guid.NewGuid(), RoundType = RoundType.Screening, Order = 1, Name = "Vòng 1: Xét hồ sơ" },
                    new CampaignRound { Id = Guid.NewGuid(), RoundType = RoundType.Interview, Order = 2, Name = "Vòng 2: Phỏng vấn" }
                ]
            });
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    /// <summary>Only the two demo clubs (no campaign). Also used by <c>StaffAccountSeeder</c>.</summary>
    public static async Task SeedClubsAsync(AppDbContext db, TimeProvider timeProvider, CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        await AddClubIfMissingAsync(db, MediaClubId, MediaClubSlug, "CLB Truyền thông",
            "Câu lạc bộ truyền thông và sáng tạo nội dung.", now, cancellationToken);
        await AddClubIfMissingAsync(db, CodingClubId, "clb-lap-trinh", "CLB Lập trình",
            "Câu lạc bộ lập trình và phát triển phần mềm.", now, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }

    private static async Task AddClubIfMissingAsync(AppDbContext db, Guid id, string slug, string name,
        string description, DateTime now, CancellationToken cancellationToken)
    {
        if (!await db.Clubs.AnyAsync(club => club.Id == id || club.Slug == slug, cancellationToken))
        {
            db.Clubs.Add(new Club { Id = id, Slug = slug, Name = name, Description = description, CreatedAt = now });
        }
    }
}
