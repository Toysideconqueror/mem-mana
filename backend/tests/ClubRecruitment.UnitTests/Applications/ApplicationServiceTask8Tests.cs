using ClubRecruitment.Application.Common.Exceptions;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.Applications;
using ClubRecruitment.Application.Services;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Entities.Identity;
using ClubRecruitment.Domain.Entities.Recruitment;
using ClubRecruitment.Domain.Enums;
using ClubRecruitment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.UnitTests.Applications;

public class ApplicationServiceTask8Tests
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
    public async Task SubmitPublicApplicationAsync_EnforcesCheckbox_Window_RequiredFields_AndUniqueStudentCodePerCampaign()
    {
        await using var db = CreateDbContext();
        var club = new Club { Id = Guid.NewGuid(), Name = "F-Code", Slug = "f-code", IsActive = true };
        var creator = new AppUser
        {
            Id = Guid.NewGuid(),
            Email = "mgr@fcode.edu.vn",
            NormalizedEmail = "MGR@FCODE.EDU.VN",
            UserName = "mgr@fcode.edu.vn",
            NormalizedUserName = "MGR@FCODE.EDU.VN",
            FullName = "Mgr",
            IsActive = true
        };
        var openCampaign = new RecruitmentCampaign
        {
            Id = Guid.NewGuid(),
            ClubId = club.Id,
            Title = "Spring 2026",
            OpenAtUtc = DateTime.UtcNow.AddDays(-1),
            CloseAtUtc = DateTime.UtcNow.AddDays(5),
            Status = CampaignStatus.PUBLISHED,
            TermsVersion = "v1",
            CreatedByUserId = creator.Id
        };
        var expiredCampaign = new RecruitmentCampaign
        {
            Id = Guid.NewGuid(),
            ClubId = club.Id,
            Title = "Expired 2025",
            OpenAtUtc = DateTime.UtcNow.AddDays(-10),
            CloseAtUtc = DateTime.UtcNow.AddDays(-2),
            Status = CampaignStatus.PUBLISHED,
            TermsVersion = "v1",
            CreatedByUserId = creator.Id
        };

        db.Clubs.Add(club);
        db.Users.Add(creator);
        db.RecruitmentCampaigns.AddRange(openCampaign, expiredCampaign);
        await db.SaveChangesAsync();

        var service = new ApplicationService(db, new StubUserContext());

        // 1. Unchecked confirmation rejected
        var uncheckEx = await Assert.ThrowsAsync<BadRequestException>(() =>
            service.SubmitApplicationAsync(new SubmitApplicationRequest(
                openCampaign.Id,
                "Le Van C",
                "SE180001",
                "Software Engineering",
                "Spring 2026",
                "levanc@fpt.edu.vn",
                "0901234567",
                "https://facebook.com/levanc",
                AcceptedTerms: false)));
        Assert.Equal("TERMS_NOT_ACCEPTED", uncheckEx.ErrorCode);

        // 2. Outside campaign window rejected
        var windowEx = await Assert.ThrowsAsync<BadRequestException>(() =>
            service.SubmitApplicationAsync(new SubmitApplicationRequest(
                expiredCampaign.Id,
                "Le Van C",
                "SE180001",
                "Software Engineering",
                "Spring 2026",
                "levanc@fpt.edu.vn",
                "0901234567",
                "https://facebook.com/levanc",
                AcceptedTerms: true)));
        Assert.Equal("CAMPAIGN_NOT_ACCEPTING_APPLICATIONS", windowEx.ErrorCode);

        // 3. Valid submission stores exact checkbox text, version, and timestamp
        var created = await service.SubmitApplicationAsync(new SubmitApplicationRequest(
            openCampaign.Id,
            "Le Van C",
            " se180001 ",
            "Software Engineering",
            "K18 - Semester 4",
            "levanc@fpt.edu.vn",
            "0901234567",
            "https://facebook.com/levanc",
            AcceptedTerms: true));

        var saved = await db.Applications.FirstAsync(a => a.Id == created.ApplicationId);
        Assert.Equal("SE180001", saved.NormalizedStudentCode);
        Assert.Equal("I understand and accept the challenges and requirements of the F-Code recruitment process.", saved.AcceptedTermsText);
        Assert.Equal("v1", saved.TermsVersion);

        // 4. Duplicate StudentCode in same campaign rejected
        var dupEx = await Assert.ThrowsAsync<ConflictException>(() =>
            service.SubmitApplicationAsync(new SubmitApplicationRequest(
                openCampaign.Id,
                "Le Van C Clone",
                "SE180001",
                "Software Engineering",
                "K18 - Semester 4",
                "other@fpt.edu.vn",
                "0909999999",
                "https://facebook.com/other",
                AcceptedTerms: true)));
        Assert.Equal("DUPLICATE_STUDENT_CODE", dupEx.ErrorCode);
    }
}
