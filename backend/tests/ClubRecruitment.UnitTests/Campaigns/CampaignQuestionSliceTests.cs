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

public class CampaignQuestionSliceTests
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
    public async Task ConfigureCampaignQuestions_ValidatesTypesAndOptions_OrdersByDisplayOrder_AndExposesInPublicDetail()
    {
        await using var db = CreateDbContext();
        var club = new Club { Id = Guid.NewGuid(), Name = "F-Code", Slug = "f-code", IsActive = true };
        var recruiter = new AppUser
        {
            Id = Guid.NewGuid(),
            Email = "rec@fcode.edu.vn",
            NormalizedEmail = "REC@FCODE.EDU.VN",
            UserName = "rec@fcode.edu.vn",
            NormalizedUserName = "REC@FCODE.EDU.VN",
            FullName = "Recruiter",
            IsActive = true
        };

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
        await db.SaveChangesAsync();

        var service = new CampaignService(db, new MutableUserContext(recruiter.Id));
        var now = DateTime.UtcNow;

        var draft = await service.CreateDraftAsync(new CreateCampaignRequest(
            club.Id,
            "Spring 2027",
            "Join F-Code",
            "Passionate learners",
            now.AddDays(-1),
            now.AddDays(10)));

        // 1. Choice question without at least 2 options is rejected
        var missingOptsEx = await Assert.ThrowsAsync<BadRequestException>(() =>
            service.CreateCampaignQuestionAsync(
                draft.Id,
                new UpsertCampaignQuestionRequest(
                    "Preferred track?",
                    null,
                    CampaignQuestionType.SINGLE_CHOICE,
                    IsRequired: true,
                    DisplayOrder: 1,
                    MaxLength: null,
                    Options: [new CampaignQuestionOptionInput("backend", "Backend", 1)])));
        Assert.Equal("CHOICE_OPTIONS_REQUIRED", missingOptsEx.ErrorCode);

        // 2. Text question with choice options is rejected
        var textWithOptsEx = await Assert.ThrowsAsync<BadRequestException>(() =>
            service.CreateCampaignQuestionAsync(
                draft.Id,
                new UpsertCampaignQuestionRequest(
                    "Why join?",
                    null,
                    CampaignQuestionType.LONG_TEXT,
                    IsRequired: true,
                    DisplayOrder: 2,
                    MaxLength: 1000,
                    Options:
                    [
                        new CampaignQuestionOptionInput("a", "A", 1),
                        new CampaignQuestionOptionInput("b", "B", 2)
                    ])));
        Assert.Equal("OPTIONS_NOT_ALLOWED_FOR_TEXT_QUESTION", textWithOptsEx.ErrorCode);

        // 3. Create valid LONG_TEXT (order 2), SHORT_TEXT (order 1), SINGLE_CHOICE (order 3), MULTIPLE_CHOICE (order 4)
        await service.CreateCampaignQuestionAsync(
            draft.Id,
            new UpsertCampaignQuestionRequest(
                "Tell us about a project you built",
                "Share GitHub link if any",
                CampaignQuestionType.LONG_TEXT,
                IsRequired: true,
                DisplayOrder: 2,
                MaxLength: 1500,
                Options: null));

        await service.CreateCampaignQuestionAsync(
            draft.Id,
            new UpsertCampaignQuestionRequest(
                "GitHub username",
                null,
                CampaignQuestionType.SHORT_TEXT,
                IsRequired: false,
                DisplayOrder: 1,
                MaxLength: 100,
                Options: null));

        await service.CreateCampaignQuestionAsync(
            draft.Id,
            new UpsertCampaignQuestionRequest(
                "Primary role preference",
                null,
                CampaignQuestionType.SINGLE_CHOICE,
                IsRequired: true,
                DisplayOrder: 3,
                MaxLength: null,
                Options:
                [
                    new CampaignQuestionOptionInput("fe", "Frontend", 1),
                    new CampaignQuestionOptionInput("be", "Backend", 2)
                ]));

        var q4 = await service.CreateCampaignQuestionAsync(
            draft.Id,
            new UpsertCampaignQuestionRequest(
                "Programming languages known",
                null,
                CampaignQuestionType.MULTIPLE_CHOICE,
                IsRequired: false,
                DisplayOrder: 4,
                MaxLength: null,
                Options:
                [
                    new CampaignQuestionOptionInput("csharp", "C#", 1),
                    new CampaignQuestionOptionInput("ts", "TypeScript", 2),
                    new CampaignQuestionOptionInput("py", "Python", 3)
                ]));

        await service.PublishCampaignAsync(draft.Id);

        var publicDetail = await service.GetPublicCampaignDetailAsync(draft.Id);
        Assert.Equal(4, publicDetail.Questions.Count);
        Assert.Equal("GitHub username", publicDetail.Questions[0].Prompt);
        Assert.Equal("Tell us about a project you built", publicDetail.Questions[1].Prompt);
        Assert.Equal(2, publicDetail.Questions[2].Options.Count);
        Assert.Equal(3, publicDetail.Questions[3].Options.Count);

        // Soft deactivate q4 -> hidden from public detail, still only 2 rounds in campaign!
        await service.DeactivateCampaignQuestionAsync(draft.Id, q4.Id);
        var afterDeactivate = await service.GetPublicCampaignDetailAsync(draft.Id);
        Assert.Equal(3, afterDeactivate.Questions.Count);
        Assert.Equal(2, afterDeactivate.Rounds.Count);
    }
}
