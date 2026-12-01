using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.Screening;
using ClubRecruitment.Application.Services;
using ClubRecruitment.Domain.Entities.Applications;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Entities.Identity;
using ClubRecruitment.Domain.Entities.Recruitment;
using ClubRecruitment.Domain.Enums;
using ClubRecruitment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using ApplicantEntity = ClubRecruitment.Domain.Entities.Applications.Application;

namespace ClubRecruitment.UnitTests.Screening;

public class ScreeningTask10Tests
{
    private sealed class StubUserContext(Guid? userId = null) : ICurrentUserContext
    {
        public Guid? UserId => userId;
    }

    private static AppDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }

    [Fact]
    public async Task RecordScreeningDecision_SeparatesInternalDecisionFromPublicLookup()
    {
        await using var db = CreateDbContext();
        var club = new Club { Id = Guid.NewGuid(), Name = "F-Code", Slug = "f-code", IsActive = true };
        var recruiter = new AppUser
        {
            Id = Guid.NewGuid(),
            Email = "recruiter@fcode.edu.vn",
            NormalizedEmail = "RECRUITER@FCODE.EDU.VN",
            UserName = "recruiter@fcode.edu.vn",
            NormalizedUserName = "RECRUITER@FCODE.EDU.VN",
            FullName = "Recruiter",
            IsActive = true
        };
        var campaign = new RecruitmentCampaign
        {
            Id = Guid.NewGuid(),
            ClubId = club.Id,
            Title = "Spring 2026",
            OpenAtUtc = DateTime.UtcNow.AddDays(-2),
            CloseAtUtc = DateTime.UtcNow.AddDays(5),
            Status = CampaignStatus.PUBLISHED,
            TermsVersion = "v1",
            CreatedByUserId = recruiter.Id
        };
        var screeningRound = new CampaignRound
        {
            Id = Guid.NewGuid(),
            CampaignId = campaign.Id,
            RoundType = CampaignRoundType.SCREENING,
            RoundOrder = 1,
            Title = "Screening"
        };
        var app = new ApplicantEntity
        {
            Id = Guid.NewGuid(),
            CampaignId = campaign.Id,
            FullName = "Tran Van F",
            StudentCode = "SE200001",
            NormalizedStudentCode = "SE200001",
            Major = "SE",
            Semester = "K20",
            Email = "tranvanf@fpt.edu.vn",
            NormalizedEmail = "TRANVANF@FPT.EDU.VN",
            PhoneNumber = "0900000001",
            FacebookUrl = "https://facebook.com/f",
            AcceptedTermsText = "Accepted",
            TermsVersion = "v1",
            AcceptedTermsAtUtc = DateTime.UtcNow,
            SubmittedAtUtc = DateTime.UtcNow
        };
        var rawToken = "lookup-token-f-1234567890";
        var tokenHash = ClubRecruitment.Application.Common.Utilities.ApplicationTokenHelper.ComputeSha256Hex(rawToken);

        db.Clubs.Add(club);
        db.Users.Add(recruiter);
        db.ClubUserPermissions.Add(new ClubUserPermission
        {
            ClubId = club.Id,
            UserId = recruiter.Id,
            Email = recruiter.Email!,
            NormalizedEmail = recruiter.NormalizedEmail!,
            Role = ClubRole.RECRUITER,
            Status = ClubPermissionStatus.ACTIVE,
            GrantedByUserId = recruiter.Id,
            GrantedAtUtc = DateTime.UtcNow
        });
        db.RecruitmentCampaigns.Add(campaign);
        db.CampaignRounds.Add(screeningRound);
        db.Applications.Add(app);
        db.ApplicationAccessTokens.Add(new ApplicationAccessToken
        {
            ApplicationId = app.Id,
            TokenHash = tokenHash,
            ExpiresAtUtc = DateTime.UtcNow.AddDays(30)
        });
        await db.SaveChangesAsync();

        var screeningService = new ScreeningService(db, new StubUserContext(recruiter.Id));
        var recorded = await screeningService.RecordScreeningDecisionAsync(
            app.Id,
            new RecordScreeningDecisionRequest(RoundDecision.PASS, "Strong GitHub portfolio"));

        Assert.Equal(RoundDecision.PASS, recorded.Decision);
        Assert.False(recorded.IsPublished);
        Assert.Equal("Strong GitHub portfolio", recorded.InternalNote);

        // Before publishing, applicant lookup MUST NOT see internal PASS or internal note!
        var appService = new ApplicationService(db, new StubUserContext(null));
        var publicStatus = await appService.LookupApplicationByTokenAsync(rawToken);
        Assert.Null(publicStatus.ScreeningDecision);
        Assert.Equal("SUBMITTED", publicStatus.CurrentStage);
    }
}
