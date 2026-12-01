using ClubRecruitment.Application.Common.Exceptions;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.Campaigns;
using ClubRecruitment.Application.Services;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Entities.Identity;
using ClubRecruitment.Domain.Enums;
using ClubRecruitment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.UnitTests.Campaigns;

public class CampaignServiceTests
{
    private sealed class MutableUserContext(Guid? userId = null) : ICurrentUserContext
    {
        public Guid? UserId { get; set; } = userId;
    }

    private static AppDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }

    [Fact]
    public async Task CreateDraft_ValidatesWindow_CreatesTwoRounds_HidesDraftFromPublic_AndPublishesCleanly()
    {
        await using var db = CreateDbContext();
        var clubA = new Club { Id = Guid.NewGuid(), Name = "F-Code", Slug = "f-code", IsActive = true };
        var clubB = new Club { Id = Guid.NewGuid(), Name = "Design Club", Slug = "design-club", IsActive = true };
        var managerA = new AppUser
        {
            Id = Guid.NewGuid(),
            Email = "managerA@gmail.com",
            NormalizedEmail = "MANAGERA@GMAIL.COM",
            UserName = "managerA@gmail.com",
            NormalizedUserName = "MANAGERA@GMAIL.COM",
            FullName = "Manager A",
            IsActive = true
        };
        var managerB = new AppUser
        {
            Id = Guid.NewGuid(),
            Email = "managerB@gmail.com",
            NormalizedEmail = "MANAGERB@GMAIL.COM",
            UserName = "managerB@gmail.com",
            NormalizedUserName = "MANAGERB@GMAIL.COM",
            FullName = "Manager B",
            IsActive = true
        };

        db.Clubs.AddRange(clubA, clubB);
        db.Users.AddRange(managerA, managerB);
        db.ClubUserPermissions.AddRange(
            new ClubUserPermission
            {
                ClubId = clubA.Id,
                UserId = managerA.Id,
                Email = managerA.Email!,
                NormalizedEmail = managerA.NormalizedEmail!,
                Role = ClubRole.CLUB_MANAGER,
                Status = ClubPermissionStatus.ACTIVE,
                GrantedByUserId = managerA.Id,
                GrantedAtUtc = DateTime.UtcNow
            },
            new ClubUserPermission
            {
                ClubId = clubB.Id,
                UserId = managerB.Id,
                Email = managerB.Email!,
                NormalizedEmail = managerB.NormalizedEmail!,
                Role = ClubRole.CLUB_MANAGER,
                Status = ClubPermissionStatus.ACTIVE,
                GrantedByUserId = managerB.Id,
                GrantedAtUtc = DateTime.UtcNow
            });
        await db.SaveChangesAsync();

        var ctx = new MutableUserContext(managerA.Id);
        var service = new CampaignService(db, ctx);

        var now = DateTime.UtcNow;

        // Invalid time window rejected
        var invalidEx = await Assert.ThrowsAsync<BadRequestException>(() =>
            service.CreateDraftAsync(new CreateCampaignRequest(
                clubA.Id,
                "Fall 2026",
                "Join F-Code",
                "Passionate students",
                now.AddDays(5),
                now.AddDays(2))));
        Assert.Equal("INVALID_CAMPAIGN_WINDOW", invalidEx.ErrorCode);

        // Create valid draft
        var draft = await service.CreateDraftAsync(new CreateCampaignRequest(
            clubA.Id,
            "Fall 2026 Recruitment",
            "Join F-Code",
            "All majors welcome",
            now.AddDays(-1),
            now.AddDays(7)));

        Assert.Equal(CampaignStatus.DRAFT, draft.Status);
        Assert.Equal(2, draft.Rounds.Count);
        Assert.Contains(draft.Rounds, r => r.RoundType == CampaignRoundType.SCREENING);
        Assert.Contains(draft.Rounds, r => r.RoundType == CampaignRoundType.INTERVIEW);

        // Draft MUST NOT appear in public list or public detail!
        Assert.Empty(await service.GetPublicCampaignsAsync(null));
        await Assert.ThrowsAsync<NotFoundException>(() => service.GetPublicCampaignDetailAsync(draft.Id));

        // Staff of Club B cannot view or publish Club A's draft!
        ctx.UserId = managerB.Id;
        await Assert.ThrowsAsync<ForbiddenException>(() => service.GetManagedCampaignDetailAsync(draft.Id));
        await Assert.ThrowsAsync<ForbiddenException>(() => service.PublishCampaignAsync(draft.Id));

        // Manager A publishes -> now visible on public endpoints with exact checkbox statement!
        ctx.UserId = managerA.Id;
        var published = await service.PublishCampaignAsync(draft.Id);
        Assert.Equal(CampaignStatus.PUBLISHED, published.Status);

        var publicList = await service.GetPublicCampaignsAsync(null);
        Assert.Single(publicList);

        var publicDetail = await service.GetPublicCampaignDetailAsync(draft.Id);
        Assert.Equal("I understand and accept the challenges and requirements of the F-Code recruitment process.", publicDetail.RequiredConfirmationText);
    }
}
