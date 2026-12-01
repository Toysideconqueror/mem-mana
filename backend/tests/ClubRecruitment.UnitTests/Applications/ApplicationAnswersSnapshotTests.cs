using ClubRecruitment.Application.Common.Exceptions;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.Applications;
using ClubRecruitment.Application.DTOs.Campaigns;
using ClubRecruitment.Application.Services;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Entities.Identity;
using ClubRecruitment.Domain.Enums;
using ClubRecruitment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.UnitTests.Applications;

public class ApplicationAnswersSnapshotTests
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
    public async Task SubmitApplicationWithAnswers_ValidatesAllRules_AndPreservesSnapshotsAfterQuestionConfigEdits()
    {
        await using var db = CreateDbContext();
        var club = new Club { Id = Guid.NewGuid(), Name = "F-Code", Slug = "f-code", IsActive = true };
        var recruiter = new AppUser
        {
            Id = Guid.NewGuid(), Email = "rec@fcode.edu.vn", NormalizedEmail = "REC@FCODE.EDU.VN",
            UserName = "rec@fcode.edu.vn", NormalizedUserName = "REC@FCODE.EDU.VN", FullName = "Rec", IsActive = true
        };

        db.Clubs.Add(club);
        db.Users.Add(recruiter);
        db.ClubUserPermissions.Add(new ClubUserPermission
        {
            ClubId = club.Id, UserId = recruiter.Id, Email = recruiter.Email!, NormalizedEmail = recruiter.NormalizedEmail!,
            Role = ClubRole.RECRUITER, Status = ClubPermissionStatus.ACTIVE, GrantedByUserId = recruiter.Id, GrantedAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var ctx = new MutableUserContext(recruiter.Id);
        var campaignService = new CampaignService(db, ctx);
        var now = DateTime.UtcNow;

        var campaign = await campaignService.CreateDraftAsync(new CreateCampaignRequest(
            club.Id, "Fall 2027", "Join us", null, now.AddDays(-1), now.AddDays(7)));
        var otherCampaign = await campaignService.CreateDraftAsync(new CreateCampaignRequest(
            club.Id, "Other 2027", "Other", null, now.AddDays(-1), now.AddDays(7)));

        var qShort = await campaignService.CreateCampaignQuestionAsync(
            campaign.Id,
            new UpsertCampaignQuestionRequest(
                "Original Short Prompt", null, CampaignQuestionType.SHORT_TEXT,
                IsRequired: true, DisplayOrder: 1, MaxLength: 20));

        var qSingle = await campaignService.CreateCampaignQuestionAsync(
            campaign.Id,
            new UpsertCampaignQuestionRequest(
                "Original Track Question", null, CampaignQuestionType.SINGLE_CHOICE,
                IsRequired: true, DisplayOrder: 2, MaxLength: null,
                Options:
                [
                    new CampaignQuestionOptionInput("be", "Backend Engineering", 1),
                    new CampaignQuestionOptionInput("fe", "Frontend Engineering", 2)
                ]));

        var qMulti = await campaignService.CreateCampaignQuestionAsync(
            campaign.Id,
            new UpsertCampaignQuestionRequest(
                "Known Skills", null, CampaignQuestionType.MULTIPLE_CHOICE,
                IsRequired: false, DisplayOrder: 3, MaxLength: null,
                Options:
                [
                    new CampaignQuestionOptionInput("dotnet", ".NET Core", 1),
                    new CampaignQuestionOptionInput("sql", "PostgreSQL", 2),
                    new CampaignQuestionOptionInput("docker", "Docker", 3)
                ]));

        var qForeign = await campaignService.CreateCampaignQuestionAsync(
            otherCampaign.Id,
            new UpsertCampaignQuestionRequest(
                "Foreign Question", null, CampaignQuestionType.SHORT_TEXT,
                IsRequired: false, DisplayOrder: 1, MaxLength: 50));

        await campaignService.PublishCampaignAsync(campaign.Id);

        ctx.UserId = null;
        var appService = new ApplicationService(db, ctx);

        // 1. Missing required question rejected
        var missingReqEx = await Assert.ThrowsAsync<BadRequestException>(() =>
            appService.SubmitApplicationAsync(new SubmitApplicationRequest(
                campaign.Id, "Nguyen A", "SE310001", "SE", "K20", "a@fpt.edu.vn", "0901", "https://facebook.com/a",
                AcceptedTerms: true,
                Answers: [new SubmitApplicationAnswerRequest(qShort.Id, "Hello", null)])));
        Assert.Equal("REQUIRED_QUESTION_UNANSWERED", missingReqEx.ErrorCode);

        // 2. Exceeding MaxLength (20) rejected
        var maxLenEx = await Assert.ThrowsAsync<BadRequestException>(() =>
            appService.SubmitApplicationAsync(new SubmitApplicationRequest(
                campaign.Id, "Nguyen A", "SE310001", "SE", "K20", "a@fpt.edu.vn", "0901", "https://facebook.com/a",
                AcceptedTerms: true,
                Answers:
                [
                    new SubmitApplicationAnswerRequest(qShort.Id, "This text is way longer than 20 chars!", null),
                    new SubmitApplicationAnswerRequest(qSingle.Id, null, ["be"])
                ])));
        Assert.Equal("ANSWER_TOO_LONG", maxLenEx.ErrorCode);

        // 3. Invalid choice option rejected
        var badOptEx = await Assert.ThrowsAsync<BadRequestException>(() =>
            appService.SubmitApplicationAsync(new SubmitApplicationRequest(
                campaign.Id, "Nguyen A", "SE310001", "SE", "K20", "a@fpt.edu.vn", "0901", "https://facebook.com/a",
                AcceptedTerms: true,
                Answers:
                [
                    new SubmitApplicationAnswerRequest(qShort.Id, "Short ok", null),
                    new SubmitApplicationAnswerRequest(qSingle.Id, null, ["non-existent-option"])
                ])));
        Assert.Equal("INVALID_CHOICE_OPTION", badOptEx.ErrorCode);

        // 4. Question from another campaign rejected
        var foreignEx = await Assert.ThrowsAsync<BadRequestException>(() =>
            appService.SubmitApplicationAsync(new SubmitApplicationRequest(
                campaign.Id, "Nguyen A", "SE310001", "SE", "K20", "a@fpt.edu.vn", "0901", "https://facebook.com/a",
                AcceptedTerms: true,
                Answers:
                [
                    new SubmitApplicationAnswerRequest(qShort.Id, "Short ok", null),
                    new SubmitApplicationAnswerRequest(qSingle.Id, null, ["be"]),
                    new SubmitApplicationAnswerRequest(qForeign.Id, "Hack", null)
                ])));
        Assert.Equal("INVALID_QUESTION_FOR_CAMPAIGN", foreignEx.ErrorCode);

        // 5. Valid submission in ONE final request succeeds!
        var submitted = await appService.SubmitApplicationAsync(new SubmitApplicationRequest(
            campaign.Id, "Nguyen A", "SE310001", "SE", "K20", "a@fpt.edu.vn", "0901", "https://facebook.com/a",
            AcceptedTerms: true,
            Answers:
            [
                new SubmitApplicationAnswerRequest(qShort.Id, "My short answer", null),
                new SubmitApplicationAnswerRequest(qSingle.Id, null, ["be"]),
                new SubmitApplicationAnswerRequest(qMulti.Id, null, ["dotnet", "sql"])
            ]));

        // 6. Recruiter LATER edits question prompts and option labels!
        ctx.UserId = recruiter.Id;
        await campaignService.UpdateCampaignQuestionAsync(
            campaign.Id,
            qShort.Id,
            new UpsertCampaignQuestionRequest(
                "COMPLETELY CHANGED PROMPT", null, CampaignQuestionType.SHORT_TEXT,
                IsRequired: true, DisplayOrder: 1, MaxLength: 20));

        await campaignService.UpdateCampaignQuestionAsync(
            campaign.Id,
            qSingle.Id,
            new UpsertCampaignQuestionRequest(
                "CHANGED TRACK PROMPT", null, CampaignQuestionType.SINGLE_CHOICE,
                IsRequired: true, DisplayOrder: 2, MaxLength: null,
                Options:
                [
                    new CampaignQuestionOptionInput("be", "RENAMED LABEL TO AI", 1),
                    new CampaignQuestionOptionInput("mobile", "Mobile Dev", 2)
                ]));

        // 7. Viewing the previously submitted application MUST preserve the ORIGINAL prompts & labels at submission time!
        var managedDetail = await appService.GetManagedApplicationByIdAsync(submitted.ApplicationId);
        Assert.Equal(3, managedDetail.Answers.Count);

        Assert.Equal("Original Short Prompt", managedDetail.Answers[0].QuestionPrompt);
        Assert.Equal("My short answer", managedDetail.Answers[0].AnswerText);

        Assert.Equal("Original Track Question", managedDetail.Answers[1].QuestionPrompt);
        Assert.Single(managedDetail.Answers[1].SelectedOptions);
        Assert.Equal("Backend Engineering", managedDetail.Answers[1].SelectedOptions[0].Label);

        Assert.Equal(2, managedDetail.Answers[2].SelectedOptions.Count);
        Assert.Contains(managedDetail.Answers[2].SelectedOptions, o => o.Label == ".NET Core");
        Assert.Contains(managedDetail.Answers[2].SelectedOptions, o => o.Label == "PostgreSQL");
    }
}
