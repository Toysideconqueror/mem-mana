using ClubRecruitment.Domain.Entities.Email;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.Clubs;
using ClubRecruitment.Application.DTOs.Screening;
using ClubRecruitment.Application.Services;
using ClubRecruitment.Domain.Entities.Applications;
using ClubRecruitment.Domain.Entities.Campaigns;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Entities.Screening;
using ClubRecruitment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ApplicationEntity = ClubRecruitment.Domain.Entities.Applications.Application;

namespace ClubRecruitment.IntegrationTests;

/// <summary>T10: staff record the SCREENING decision internally. T11: a manager publishes it, invites PASS.</summary>
public sealed class ScreeningApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly RecordingEmailSender _emails = new();
    private HttpClient? _client;

    private HttpClient Client => _client ??= SubmitApplicationTests.ClientWith(factory, _emails);

    [Fact]
    public async Task SaveResult_ByManager_IsStoredUnpublished()
    {
        var c = await CampaignAsync();
        var managerEmail = NewEmail();
        var manager = await StaffAsync(c.ClubId, "MANAGER", managerEmail);
        var applicationId = await ApplicationAsync(c.CampaignId);

        var response = await SaveAsync(manager, applicationId, "PASS", "  Hồ sơ tốt  ");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(applicationId, body.GetProperty("applicationId").GetGuid());
        Assert.Equal("PASS", body.GetProperty("decision").GetString());
        Assert.Equal("Hồ sơ tốt", body.GetProperty("note").GetString());
        Assert.False(body.GetProperty("isPublished").GetBoolean());
        var result = await ResultAsync(applicationId);
        Assert.Equal(RoundType.Screening, result.RoundType);
        Assert.Equal(managerEmail, result.DecidedBy);
        Assert.Empty(_emails.Sent);
    }

    [Fact]
    public async Task SaveResult_AgainOrInParallel_KeepsOneRowWithTheLastDecision()
    {
        var c = await CampaignAsync();
        var recruiter = await StaffAsync(c.ClubId, "RECRUITER");
        var applicationId = await ApplicationAsync(c.CampaignId);

        var parallel = await Task.WhenAll(Enumerable.Range(0, 8).Select(i =>
            SaveAsync(recruiter, applicationId, i % 2 == 0 ? "PASS" : "FAIL")));
        var last = await SaveAsync(recruiter, applicationId, "FAIL", null);

        Assert.All(parallel, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        Assert.Equal(HttpStatusCode.OK, last.StatusCode);
        using var scope = factory.Services.CreateScope();
        var rows = await scope.ServiceProvider.GetRequiredService<AppDbContext>().RoundResults
            .Where(r => r.ApplicationId == applicationId).ToListAsync();
        var row = Assert.Single(rows);
        Assert.Equal(RoundDecision.Fail, row.Decision);
        Assert.Null(row.Note);
    }

    [Theory]
    [InlineData("INTERVIEWER")]
    [InlineData("OTHER_CLUB_MANAGER")]
    [InlineData("NONE")]
    public async Task SaveResult_WithoutManagerOrRecruiterRole_IsForbidden(string who)
    {
        var c = await CampaignAsync();
        var other = await CampaignAsync();
        var token = who switch
        {
            "OTHER_CLUB_MANAGER" => await StaffAsync(other.ClubId, "MANAGER"),
            "NONE" => await LoginAsync(NewEmail()),
            _ => await StaffAsync(c.ClubId, who)
        };

        var response = await SaveAsync(token, await ApplicationAsync(c.CampaignId), "PASS");

        await FoundationTests.AssertErrorAsync(response, HttpStatusCode.Forbidden, "CLUB_PERMISSION_REQUIRED");
    }

    [Theory]
    [InlineData("pass", null, "decision")]
    [InlineData("MAYBE", null, "decision")]
    [InlineData(null, null, "decision")]
    [InlineData("PASS", 2001, "note")]
    public async Task SaveResult_InvalidBody_IsAValidationError(string? decision, int? noteLength, string field)
    {
        var c = await CampaignAsync();
        var manager = await StaffAsync(c.ClubId, "MANAGER");
        var note = noteLength is null ? null : new string('a', noteLength.Value);

        var response = await SaveAsync(manager, await ApplicationAsync(c.CampaignId), decision, note);

        var error = await FoundationTests.AssertErrorAsync(response, HttpStatusCode.BadRequest, "VALIDATION_ERROR");
        Assert.True(error.GetProperty("details").TryGetProperty(field, out _));
    }

    [Fact]
    public async Task SaveResult_UnknownApplication_IsNotFound_CancelledCampaign_IsAConflict()
    {
        var admin = await LoginAsync(ApiFactory.SystemAdminEmail);
        var cancelled = await CampaignAsync(CampaignStatus.Cancelled);

        var unknown = await SaveAsync(admin, Guid.NewGuid(), "PASS");
        var onCancelled = await SaveAsync(admin, await ApplicationAsync(cancelled.CampaignId), "PASS");

        await FoundationTests.AssertErrorAsync(unknown, HttpStatusCode.NotFound, "APPLICATION_NOT_FOUND");
        await FoundationTests.AssertErrorAsync(onCancelled, HttpStatusCode.Conflict, "CAMPAIGN_CANCELLED");
    }

    [Fact]
    public async Task Publish_PublishesAllDecisions_InvitesPass_EmailsEveryone_WithoutTheNote()
    {
        var c = await CampaignAsync();
        var managerEmail = NewEmail();
        var manager = await StaffAsync(c.ClubId, "MANAGER", managerEmail);
        var pass1 = await DecidedAsync(manager, c.CampaignId, "PASS", "ghi chú nội bộ bí mật");
        var pass2 = await DecidedAsync(manager, c.CampaignId, "PASS");
        var fail = await DecidedAsync(manager, c.CampaignId, "FAIL", "ghi chú nội bộ bí mật");
        var deadline = DateTime.UtcNow.AddDays(3);

        var response = await PublishAsync(manager, c.CampaignId, deadline);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(3, body.GetProperty("publishedCount").GetInt32());
        Assert.Equal(2, body.GetProperty("passCount").GetInt32());
        Assert.Equal(1, body.GetProperty("failCount").GetInt32());
        Assert.Equal(2, body.GetProperty("invitationCount").GetInt32());

        var result = await ResultAsync(pass1.Id);
        Assert.True(result.IsPublished);
        Assert.Equal(managerEmail, result.PublishedBy);
        var invitations = await InvitationsAsync(c.CampaignId);
        Assert.Equal([pass1.Id, pass2.Id], invitations.Select(i => i.ApplicationId).Order());
        Assert.All(invitations, i =>
        {
            Assert.Equal(InvitationStatus.Active, i.Status);
            Assert.True(Math.Abs((i.BookingDeadline - deadline).TotalSeconds) < 1);
        });

        var mine = _emails.Sent.Where(m => m.To == pass1.Email || m.To == pass2.Email || m.To == fail.Email).ToList();
        Assert.Equal(3, mine.Count);
        Assert.Equal(EmailType.InterviewInvitation, mine.Single(m => m.To == pass1.Email).Type);
        Assert.Equal($"application:{pass1.Id}:screening:invitation", mine.Single(m => m.To == pass1.Email).IdempotencyKey);
        Assert.Equal(EmailType.ScreeningFailed, mine.Single(m => m.To == fail.Email).Type);
        Assert.Equal($"application:{fail.Id}:screening:failed", mine.Single(m => m.To == fail.Email).IdempotencyKey);
        Assert.Equal(pass1.Id, mine.Single(m => m.To == pass1.Email).ApplicationId);
        Assert.Equal(fail.Id, mine.Single(m => m.To == fail.Email).ApplicationId);
        Assert.All(mine, m => Assert.DoesNotContain("bí mật", m.HtmlBody));
    }

    [Fact]
    public async Task Publish_Again_ChangesNothing_AndSendsNoEmail()
    {
        var c = await CampaignAsync();
        var manager = await StaffAsync(c.ClubId, "MANAGER");
        var pass = await DecidedAsync(manager, c.CampaignId, "PASS");
        await PublishAsync(manager, c.CampaignId, DateTime.UtcNow.AddDays(3));
        var before = await InvitationsAsync(c.CampaignId);

        var again = await PublishAsync(manager, c.CampaignId, DateTime.UtcNow.AddDays(9));

        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Equal(0, (await again.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("publishedCount").GetInt32());
        var after = await InvitationsAsync(c.CampaignId);
        Assert.Equal(before.Single().BookingDeadline, after.Single().BookingDeadline);
        Assert.Single(_emails.Sent, m => m.To == pass.Email);
    }

    [Fact]
    public async Task Publish_InParallel_InvitesAndEmailsEachApplicantOnce()
    {
        var c = await CampaignAsync();
        var manager = await StaffAsync(c.ClubId, "MANAGER");
        var applicants = new List<(Guid Id, string Email)>();
        for (var i = 0; i < 3; i++)
        {
            applicants.Add(await DecidedAsync(manager, c.CampaignId, "PASS"));
        }

        var responses = await Task.WhenAll(Enumerable.Range(0, 4)
            .Select(_ => PublishAsync(manager, c.CampaignId, DateTime.UtcNow.AddDays(3))));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        var published = 0;
        foreach (var response in responses)
        {
            published += (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("publishedCount").GetInt32();
        }

        Assert.Equal(3, published);
        Assert.Equal(3, (await InvitationsAsync(c.CampaignId)).Count);
        Assert.All(applicants, a => Assert.Single(_emails.Sent, m => m.To == a.Email));
    }

    [Theory]
    [InlineData("PENDING")]
    [InlineData(null)]
    public async Task Publish_WithAnUndecidedApplication_IsRefused_AndPublishesNothing(string? decision)
    {
        var c = await CampaignAsync();
        var manager = await StaffAsync(c.ClubId, "MANAGER");
        var decided = await DecidedAsync(manager, c.CampaignId, "PASS");
        var undecided = await ApplicationAsync(c.CampaignId);
        if (decision is not null)
        {
            await SaveAsync(manager, undecided, decision);
        }

        var response = await PublishAsync(manager, c.CampaignId, DateTime.UtcNow.AddDays(3));

        var error = await FoundationTests.AssertErrorAsync(response, HttpStatusCode.Conflict, "SCREENING_INCOMPLETE");
        Assert.Equal(1, error.GetProperty("details").GetProperty("undecidedCount").GetInt32());
        Assert.False((await ResultAsync(decided.Id)).IsPublished);
        Assert.Empty(await InvitationsAsync(c.CampaignId));
        Assert.DoesNotContain(_emails.Sent, m => m.To == decided.Email);
    }

    [Fact]
    public async Task Publish_LaterApplications_PublishesOnlyTheNewOnes()
    {
        var c = await CampaignAsync();
        var manager = await StaffAsync(c.ClubId, "MANAGER");
        var first = await DecidedAsync(manager, c.CampaignId, "PASS");
        await PublishAsync(manager, c.CampaignId, DateTime.UtcNow.AddDays(3));
        var late = await DecidedAsync(manager, c.CampaignId, "FAIL");

        var response = await PublishAsync(manager, c.CampaignId, DateTime.UtcNow.AddDays(3));

        Assert.Equal(1, (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("publishedCount").GetInt32());
        Assert.Single(_emails.Sent, m => m.To == first.Email);
        Assert.Single(_emails.Sent, m => m.To == late.Email && m.Type == EmailType.ScreeningFailed);
    }

    [Fact]
    public async Task SaveResult_AfterPublish_IsAConflict()
    {
        var c = await CampaignAsync();
        var manager = await StaffAsync(c.ClubId, "MANAGER");
        var pass = await DecidedAsync(manager, c.CampaignId, "PASS");
        await PublishAsync(manager, c.CampaignId, DateTime.UtcNow.AddDays(3));

        var response = await SaveAsync(manager, pass.Id, "FAIL");

        await FoundationTests.AssertErrorAsync(response, HttpStatusCode.Conflict, "SCREENING_ALREADY_PUBLISHED");
        Assert.Equal(RoundDecision.Pass, (await ResultAsync(pass.Id)).Decision);
    }

    [Fact]
    public async Task Publish_ByRecruiter_IsForbidden_BadDeadline_IsInvalid_UnknownAndCancelled()
    {
        var c = await CampaignAsync();
        var manager = await StaffAsync(c.ClubId, "MANAGER");
        var recruiter = await StaffAsync(c.ClubId, "RECRUITER");
        var cancelled = await CampaignAsync(CampaignStatus.Cancelled);
        var admin = await LoginAsync(ApiFactory.SystemAdminEmail);

        var byRecruiter = await PublishAsync(recruiter, c.CampaignId, DateTime.UtcNow.AddDays(3));
        var past = await PublishAsync(manager, c.CampaignId, DateTime.UtcNow.AddMinutes(-1));
        var missing = await SendAsync(manager, HttpMethod.Post, $"/api/campaigns/{c.CampaignId}/screening/publish", new { });
        var unknown = await PublishAsync(admin, Guid.NewGuid(), DateTime.UtcNow.AddDays(3));
        var onCancelled = await PublishAsync(admin, cancelled.CampaignId, DateTime.UtcNow.AddDays(3));

        await FoundationTests.AssertErrorAsync(byRecruiter, HttpStatusCode.Forbidden, "CLUB_PERMISSION_REQUIRED");
        await FoundationTests.AssertErrorAsync(past, HttpStatusCode.BadRequest, "VALIDATION_ERROR");
        await FoundationTests.AssertErrorAsync(missing, HttpStatusCode.BadRequest, "VALIDATION_ERROR");
        await FoundationTests.AssertErrorAsync(unknown, HttpStatusCode.NotFound, "CAMPAIGN_NOT_FOUND");
        await FoundationTests.AssertErrorAsync(onCancelled, HttpStatusCode.Conflict, "CAMPAIGN_CANCELLED");
    }

    [Fact]
    public async Task Publish_EmailProviderDown_DecisionsAndInvitationsAreKept()
    {
        var failing = SubmitApplicationTests.ClientWith(factory, new FailingEmailSender());
        var c = await CampaignAsync();
        var manager = await StaffAsync(c.ClubId, "MANAGER");
        var pass = await DecidedAsync(manager, c.CampaignId, "PASS");

        var response = await SendAsync(manager, HttpMethod.Post, $"/api/campaigns/{c.CampaignId}/screening/publish",
            new { bookingDeadline = DateTime.UtcNow.AddDays(3) }, failing);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True((await ResultAsync(pass.Id)).IsPublished);
        Assert.Single(await InvitationsAsync(c.CampaignId));
    }

    private static string NewEmail() => $"staff.{Guid.NewGuid():N}@gmail.com";

    private async Task<(Guid ClubId, Guid CampaignId)> CampaignAsync(CampaignStatus status = CampaignStatus.Published)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var club = new Club { Id = Guid.CreateVersion7(), Slug = $"clb-{Guid.NewGuid():N}", Name = "CLB T10", CreatedAt = DateTime.UtcNow };
        var campaign = new RecruitmentCampaign
        {
            Id = Guid.CreateVersion7(),
            ClubId = club.Id,
            Title = "Đợt tuyển T10",
            Status = status,
            OpenAt = DateTime.UtcNow.AddDays(-5),
            CloseAt = DateTime.UtcNow.AddDays(5),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.AddRange(club, campaign);
        await db.SaveChangesAsync();
        return (club.Id, campaign.Id);
    }

    private async Task<Guid> ApplicationAsync(Guid campaignId) => (await NewApplicationAsync(campaignId)).Id;

    private async Task<(Guid Id, string Email)> NewApplicationAsync(Guid campaignId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var application = new ApplicationEntity
        {
            Id = Guid.CreateVersion7(),
            CampaignId = campaignId,
            FullName = "Trần Thị B",
            StudentId = $"SE{Guid.NewGuid():N}"[..12].ToUpperInvariant(),
            Major = "Kỹ thuật phần mềm",
            Semester = "5",
            Email = $"applicant.{Guid.NewGuid():N}@gmail.com",
            PhoneNumber = "0900000000",
            FacebookUrl = "https://facebook.com/b",
            ConsentVersion = "test",
            ConsentText = "test",
            ConsentedAt = DateTime.UtcNow,
            SubmittedAt = DateTime.UtcNow
        };
        db.Applications.Add(application);
        await db.SaveChangesAsync();
        return (application.Id, application.Email);
    }

    private async Task<(Guid Id, string Email)> DecidedAsync(string token, Guid campaignId, string decision, string? note = null)
    {
        var application = await NewApplicationAsync(campaignId);
        Assert.Equal(HttpStatusCode.OK, (await SaveAsync(token, application.Id, decision, note)).StatusCode);
        return application;
    }

    private async Task<string> StaffAsync(Guid clubId, string role, string? email = null)
    {
        email ??= NewEmail();
        var admin = await LoginAsync(ApiFactory.SystemAdminEmail);
        var response = role == "MANAGER"
            ? await SendAsync(admin, HttpMethod.Post, $"/api/admin/clubs/{clubId}/managers", new { email })
            : await SendAsync(admin, HttpMethod.Post, $"/api/clubs/{clubId}/staff", new { email, role });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await LoginAsync(email);
    }

    private Task<HttpResponseMessage> SaveAsync(string token, Guid applicationId, string? decision, string? note = null) =>
        SendAsync(token, HttpMethod.Put, $"/api/applications/{applicationId}/screening-result", new { decision, note });

    private Task<HttpResponseMessage> PublishAsync(string token, Guid campaignId, DateTime deadline) =>
        SendAsync(token, HttpMethod.Post, $"/api/campaigns/{campaignId}/screening/publish", new { bookingDeadline = deadline });

    private async Task<RoundResult> ResultAsync(Guid applicationId)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().RoundResults.AsNoTracking()
            .SingleAsync(r => r.ApplicationId == applicationId && r.RoundType == RoundType.Screening);
    }

    private async Task<List<InterviewInvitation>> InvitationsAsync(Guid campaignId)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().InterviewInvitations.AsNoTracking()
            .Where(i => i.Application.CampaignId == campaignId).ToListAsync();
    }

    private async Task<string> LoginAsync(string email)
    {
        var response = await Client.PostAsJsonAsync("/api/dev/login", new { email });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString()!;
    }

    private Task<HttpResponseMessage> SendAsync(string token, HttpMethod method, string url, object? body = null,
        HttpClient? client = null)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return (client ?? Client).SendAsync(request);
    }
}
