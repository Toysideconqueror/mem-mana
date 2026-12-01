using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.Applications;
using ClubRecruitment.Application.DTOs.Campaigns;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Entities.Identity;
using ClubRecruitment.Domain.Entities.Recruitment;
using ClubRecruitment.Domain.Enums;
using ClubRecruitment.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ClubRecruitment.IntegrationTests.Applications;

public class ApplicationSubmissionFlowIntegrationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private const string TestConn = "Host=localhost;Port=5434;Database=club_recruitment_test;Username=postgres;Password=postgres";
    private const string TestJwtSecret = "integration-test-jwt-secret-key-at-least-32-chars";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly WebApplicationFactory<Program> _factory;

    public ApplicationSubmissionFlowIntegrationTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:DefaultConnection", TestConn);
            builder.UseSetting("Jwt:Secret", TestJwtSecret);
            builder.UseSetting("Email:SmtpHost", string.Empty);
        });
    }

    private sealed record SeededCampaign(Guid CampaignId, Guid ShortQuestionId, Guid SingleQuestionId, Guid MultiQuestionId, AppUser Manager);

    private async Task<SeededCampaign> SeedOpenCampaignWithQuestionsAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.MigrateAsync();

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var club = new Club { Id = Guid.NewGuid(), Name = $"Flow Club {suffix}", Slug = $"flow-club-{suffix}", IsActive = true };
        var manager = new AppUser
        {
            Id = Guid.NewGuid(),
            Email = $"manager-{suffix}@edu.vn",
            NormalizedEmail = $"MANAGER-{suffix}@EDU.VN".ToUpperInvariant(),
            UserName = $"manager-{suffix}@edu.vn",
            NormalizedUserName = $"MANAGER-{suffix}@EDU.VN".ToUpperInvariant(),
            FullName = "Flow Manager",
            IsActive = true,
            SecurityStamp = Guid.NewGuid().ToString()
        };
        var permission = new ClubUserPermission
        {
            Id = Guid.NewGuid(),
            ClubId = club.Id,
            UserId = manager.Id,
            Email = manager.Email,
            NormalizedEmail = manager.NormalizedEmail!,
            Role = ClubRole.CLUB_MANAGER,
            Status = ClubPermissionStatus.ACTIVE,
            GrantedByUserId = manager.Id,
            GrantedAtUtc = DateTime.UtcNow
        };
        var campaign = new RecruitmentCampaign
        {
            Id = Guid.NewGuid(),
            ClubId = club.Id,
            Title = "Flow Campaign",
            OpenAtUtc = DateTime.UtcNow.AddDays(-1),
            CloseAtUtc = DateTime.UtcNow.AddDays(7),
            Status = CampaignStatus.PUBLISHED,
            PublishedAtUtc = DateTime.UtcNow.AddDays(-1),
            TermsVersion = "v1",
            CreatedByUserId = manager.Id
        };
        var screening = new CampaignRound { Id = Guid.NewGuid(), CampaignId = campaign.Id, RoundType = CampaignRoundType.SCREENING, RoundOrder = 1, Title = "Screening" };
        var interview = new CampaignRound { Id = Guid.NewGuid(), CampaignId = campaign.Id, RoundType = CampaignRoundType.INTERVIEW, RoundOrder = 2, Title = "Interview" };

        var shortQuestion = new CampaignQuestion
        {
            Id = Guid.NewGuid(), CampaignId = campaign.Id, Prompt = "Why do you want to join?",
            QuestionType = CampaignQuestionType.SHORT_TEXT, IsRequired = true, DisplayOrder = 1, MaxLength = 50
        };
        var singleQuestion = new CampaignQuestion
        {
            Id = Guid.NewGuid(), CampaignId = campaign.Id, Prompt = "Preferred team",
            QuestionType = CampaignQuestionType.SINGLE_CHOICE, IsRequired = true, DisplayOrder = 2,
            Options =
            {
                new CampaignQuestionOption { Id = Guid.NewGuid(), Value = "tech", Label = "Technology", DisplayOrder = 1 },
                new CampaignQuestionOption { Id = Guid.NewGuid(), Value = "media", Label = "Media", DisplayOrder = 2 }
            }
        };
        var multiQuestion = new CampaignQuestion
        {
            Id = Guid.NewGuid(), CampaignId = campaign.Id, Prompt = "Skills",
            QuestionType = CampaignQuestionType.MULTIPLE_CHOICE, IsRequired = false, DisplayOrder = 3,
            Options =
            {
                new CampaignQuestionOption { Id = Guid.NewGuid(), Value = "csharp", Label = "C#", DisplayOrder = 1 },
                new CampaignQuestionOption { Id = Guid.NewGuid(), Value = "design", Label = "Design", DisplayOrder = 2 }
            }
        };

        db.Clubs.Add(club);
        db.Users.Add(manager);
        db.ClubUserPermissions.Add(permission);
        db.RecruitmentCampaigns.Add(campaign);
        db.CampaignRounds.AddRange(screening, interview);
        db.CampaignQuestions.AddRange(shortQuestion, singleQuestion, multiQuestion);
        await db.SaveChangesAsync();

        return new SeededCampaign(campaign.Id, shortQuestion.Id, singleQuestion.Id, multiQuestion.Id, manager);
    }

    private static SubmitApplicationRequest BuildRequest(SeededCampaign seeded, string studentCode, IReadOnlyList<SubmitApplicationAnswerRequest> answers) =>
        new(
            seeded.CampaignId,
            "Nguyen Van Flow",
            studentCode,
            "Software Engineering",
            "5",
            $"{studentCode.ToLowerInvariant()}@fpt.edu.vn",
            "0901234567",
            "https://facebook.com/flow.applicant",
            AcceptedTerms: true,
            Answers: answers);

    private static async Task<string?> ReadErrorCodeAsync(HttpResponseMessage response)
    {
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.TryGetProperty("errorCode", out var code) ? code.GetString() : null;
    }

    [Fact]
    public async Task PublicDetail_SingleRequestSubmit_ThenQuestionEdit_PreservesSubmissionSnapshot()
    {
        var seeded = await SeedOpenCampaignWithQuestionsAsync();
        using var client = _factory.CreateClient();

        // 1. Public campaign detail returns ordered questions + required confirmation text.
        var detail = await client.GetFromJsonAsync<PublicCampaignDetailResponse>($"/api/campaigns/{seeded.CampaignId}", JsonOptions);
        Assert.NotNull(detail);
        Assert.True(detail!.IsAcceptingApplications);
        Assert.Contains(detail.ClubName, detail.RequiredConfirmationText);
        Assert.Equal(new[] { seeded.ShortQuestionId, seeded.SingleQuestionId, seeded.MultiQuestionId }, detail.Questions.Select(q => q.Id));
        Assert.Equal(2, detail.Questions.Single(q => q.Id == seeded.SingleQuestionId).Options.Count);

        // 2. One final request containing applicant info + answers + confirmation.
        var studentCode = $"SE{Guid.NewGuid().ToString("N")[..6]}".ToUpperInvariant();
        var submit = await client.PostAsJsonAsync("/api/applications", BuildRequest(seeded, studentCode, new[]
        {
            new SubmitApplicationAnswerRequest(seeded.ShortQuestionId, TextAnswer: "I love building things"),
            new SubmitApplicationAnswerRequest(seeded.SingleQuestionId, SelectedOptionValues: new[] { "tech" }),
            new SubmitApplicationAnswerRequest(seeded.MultiQuestionId, SelectedOptionValues: new[] { "csharp", "design" })
        }), JsonOptions);
        Assert.Equal(HttpStatusCode.Created, submit.StatusCode);
        var submitted = await submit.Content.ReadFromJsonAsync<SubmitApplicationResponse>(JsonOptions);
        Assert.NotNull(submitted);

        // 3. Duplicate student code in same campaign is rejected.
        var duplicate = await client.PostAsJsonAsync("/api/applications", BuildRequest(seeded, studentCode.ToLowerInvariant(), new[]
        {
            new SubmitApplicationAnswerRequest(seeded.ShortQuestionId, TextAnswer: "again"),
            new SubmitApplicationAnswerRequest(seeded.SingleQuestionId, SelectedOptionValues: new[] { "tech" })
        }), JsonOptions);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal("DUPLICATE_STUDENT_CODE", await ReadErrorCodeAsync(duplicate));

        // 4. Club later edits question prompt and option label.
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var question = await db.CampaignQuestions.Include(q => q.Options).SingleAsync(q => q.Id == seeded.SingleQuestionId);
            question.Prompt = "EDITED prompt";
            question.Options.Single(o => o.Value == "tech").Label = "EDITED label";
            await db.SaveChangesAsync();
        }

        // 5. Staff retrieval keeps submission-time snapshots.
        string accessToken;
        using (var scope = _factory.Services.CreateScope())
        {
            accessToken = scope.ServiceProvider.GetRequiredService<IJwtTokenGenerator>().GenerateStaffToken(seeded.Manager).AccessToken;
        }
        using var staffClient = _factory.CreateClient();
        staffClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        var managed = await staffClient.GetFromJsonAsync<ManagedApplicationResponse>($"/api/applications/{submitted!.ApplicationId}", JsonOptions);
        Assert.NotNull(managed);
        Assert.Equal(3, managed!.Answers.Count);
        var singleAnswer = managed.Answers.Single(a => a.QuestionId == seeded.SingleQuestionId);
        Assert.Equal("Preferred team", singleAnswer.QuestionPrompt);
        Assert.Equal("Technology", Assert.Single(singleAnswer.SelectedOptions).Label);
        Assert.Contains(singleAnswer.AvailableOptionsAtSubmission, o => o.Value == "media");
        Assert.Equal(2, managed.Answers.Single(a => a.QuestionId == seeded.MultiQuestionId).SelectedOptions.Count);
    }

    [Theory]
    [InlineData("missing-required", "REQUIRED_QUESTION_UNANSWERED")]
    [InlineData("invalid-option", "INVALID_CHOICE_OPTION")]
    [InlineData("type-mismatch", "ANSWER_TYPE_MISMATCH")]
    [InlineData("too-long", "ANSWER_TOO_LONG")]
    [InlineData("foreign-question", "INVALID_QUESTION_FOR_CAMPAIGN")]
    [InlineData("terms-not-accepted", "TERMS_NOT_ACCEPTED")]
    public async Task Submit_InvalidAnswersOrTerms_Returns400WithStableErrorCode_AndStoresNothing(string scenario, string expectedErrorCode)
    {
        var seeded = await SeedOpenCampaignWithQuestionsAsync();
        using var client = _factory.CreateClient();
        var studentCode = $"SE{Guid.NewGuid().ToString("N")[..6]}".ToUpperInvariant();

        var validShort = new SubmitApplicationAnswerRequest(seeded.ShortQuestionId, TextAnswer: "ok");
        var validSingle = new SubmitApplicationAnswerRequest(seeded.SingleQuestionId, SelectedOptionValues: new[] { "tech" });

        IReadOnlyList<SubmitApplicationAnswerRequest> answers = scenario switch
        {
            "missing-required" => new[] { validShort },
            "invalid-option" => new[] { validShort, new SubmitApplicationAnswerRequest(seeded.SingleQuestionId, SelectedOptionValues: new[] { "not-an-option" }) },
            "type-mismatch" => new[] { new SubmitApplicationAnswerRequest(seeded.ShortQuestionId, SelectedOptionValues: new[] { "tech" }), validSingle },
            "too-long" => new[] { new SubmitApplicationAnswerRequest(seeded.ShortQuestionId, TextAnswer: new string('x', 51)), validSingle },
            "foreign-question" => new[] { validShort, validSingle, new SubmitApplicationAnswerRequest(Guid.NewGuid(), TextAnswer: "x") },
            _ => new[] { validShort, validSingle }
        };

        var request = BuildRequest(seeded, studentCode, answers);
        if (scenario == "terms-not-accepted")
        {
            request = request with { AcceptedTerms = false };
        }

        var response = await client.PostAsJsonAsync("/api/applications", request, JsonOptions);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(expectedErrorCode, await ReadErrorCodeAsync(response));

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await db.Applications.AnyAsync(a => a.CampaignId == seeded.CampaignId));
    }
}
