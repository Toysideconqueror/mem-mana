using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ClubRecruitment.Domain.Entities.Campaigns;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ClubRecruitment.IntegrationTests;

/// <summary>
/// T6: CLUB_MANAGER creates, edits and moves campaigns DRAFT → PUBLISHED → CLOSED, or CANCELLED.
/// T7: anonymous visitors see only published/closed campaigns of active clubs, without internal data.
/// </summary>
public sealed class CampaignApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly DateTime OpenAt = DateTime.UtcNow.Date.AddDays(-1);
    private static readonly DateTime CloseAt = DateTime.UtcNow.Date.AddDays(20);

    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Create_IsADraftWithBothRounds_HiddenFromPublic()
    {
        var clubId = await ClubAsync();
        var managerEmail = NewEmail();
        var manager = await GrantAsync(clubId, "MANAGER", managerEmail);

        var response = await SendAsync(manager, HttpMethod.Post, $"/api/clubs/{clubId}/campaigns",
            Body(title: "  Tuyển thành viên K20  "));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(clubId, body.GetProperty("clubId").GetGuid());
        Assert.Equal("CLB T6", body.GetProperty("clubName").GetString());
        Assert.Equal("Tuyển thành viên K20", body.GetProperty("title").GetString());
        Assert.Equal("Mô tả đợt tuyển", body.GetProperty("description").GetString());
        Assert.Equal("DRAFT", body.GetProperty("status").GetString());
        Assert.Equal(OpenAt, body.GetProperty("openAt").GetDateTime().ToUniversalTime());
        Assert.Equal(CloseAt, body.GetProperty("closeAt").GetDateTime().ToUniversalTime());
        Assert.False(body.GetProperty("isAcceptingApplications").GetBoolean());
        Assert.Equal(0, body.GetProperty("applicationCount").GetInt32());
        Assert.Equal(managerEmail, body.GetProperty("createdBy").GetString());
        var rounds = body.GetProperty("rounds").EnumerateArray().ToArray();
        Assert.Equal(["SCREENING", "INTERVIEW"], rounds.Select(r => r.GetProperty("roundType").GetString()));
        Assert.Equal([1, 2], rounds.Select(r => r.GetProperty("order").GetInt32()));
        Assert.All(rounds, r => Assert.False(string.IsNullOrWhiteSpace(r.GetProperty("name").GetString())));

        var id = body.GetProperty("id").GetGuid();
        Assert.Equal(2, await RoundCountAsync(id));
        await FoundationTests.AssertErrorAsync(await _client.GetAsync($"/api/public/campaigns/{id}"),
            HttpStatusCode.NotFound, "CAMPAIGN_NOT_FOUND");
    }

    public static TheoryData<string, object> InvalidBodies => new()
    {
        { "title", Body(title: "   ") },
        { "title", Body(title: new string('a', 201)) },
        { "description", Body(description: new string('a', 4001)) },
        { "closeAt", Body(open: CloseAt, close: CloseAt) },
        { "closeAt", Body(open: OpenAt.AddDays(-10), close: OpenAt.AddDays(-2)) }
    };

    [Theory]
    [MemberData(nameof(InvalidBodies))]
    public async Task CreateOrUpdate_InvalidData_IsAValidationError(string field, object body)
    {
        var clubId = await ClubAsync();
        var manager = await GrantAsync(clubId, "MANAGER");
        var draft = await CreatedAsync(manager, clubId);

        var create = await SendAsync(manager, HttpMethod.Post, $"/api/clubs/{clubId}/campaigns", body);
        var update = await SendAsync(manager, HttpMethod.Put, $"/api/campaigns/{draft}", body);

        foreach (var response in new[] { create, update })
        {
            var error = await FoundationTests.AssertErrorAsync(response, HttpStatusCode.BadRequest, "VALIDATION_ERROR");
            Assert.True(error.GetProperty("details").TryGetProperty(field, out _), $"details.{field} expected");
        }

        Assert.Equal(1, await CampaignCountAsync(clubId));
    }

    [Fact]
    public async Task Create_UnknownClub_IsNotFound_InactiveClub_IsAConflict()
    {
        var admin = await LoginAsync(ApiFactory.SystemAdminEmail);
        var inactive = await ClubAsync(isActive: false);

        var unknown = await SendAsync(admin, HttpMethod.Post, $"/api/clubs/{Guid.NewGuid()}/campaigns", Body());
        var closed = await SendAsync(admin, HttpMethod.Post, $"/api/clubs/{inactive}/campaigns", Body());

        await FoundationTests.AssertErrorAsync(unknown, HttpStatusCode.NotFound, "CLUB_NOT_FOUND");
        await FoundationTests.AssertErrorAsync(closed, HttpStatusCode.Conflict, "CLUB_INACTIVE");
    }

    [Theory]
    [InlineData("RECRUITER")]
    [InlineData("INTERVIEWER")]
    [InlineData("OTHER_CLUB_MANAGER")]
    public async Task Mutations_WithoutManagerRole_AreForbidden(string who)
    {
        var clubId = await ClubAsync();
        var manager = await GrantAsync(clubId, "MANAGER");
        var draft = await CreatedAsync(manager, clubId);
        var token = who == "OTHER_CLUB_MANAGER"
            ? await GrantAsync(await ClubAsync(), "MANAGER")
            : await GrantAsync(clubId, who);

        var responses = new[]
        {
            await SendAsync(token, HttpMethod.Post, $"/api/clubs/{clubId}/campaigns", Body()),
            await SendAsync(token, HttpMethod.Put, $"/api/campaigns/{draft}", Body(title: "Đổi tên")),
            await SendAsync(token, HttpMethod.Post, $"/api/campaigns/{draft}/publish"),
            await SendAsync(token, HttpMethod.Post, $"/api/campaigns/{draft}/close"),
            await SendAsync(token, HttpMethod.Post, $"/api/campaigns/{draft}/cancel")
        };

        foreach (var response in responses)
        {
            await FoundationTests.AssertErrorAsync(response, HttpStatusCode.Forbidden, "CLUB_PERMISSION_REQUIRED");
        }

        var stored = await FindAsync(draft);
        Assert.Equal(CampaignStatus.Draft, stored.Status);
        Assert.Equal("Đợt tuyển nháp", stored.Title);
        Assert.Equal(1, await CampaignCountAsync(clubId));
    }

    [Fact]
    public async Task ListAndGet_ForManagerAndRecruiter_IncludeDrafts_NewestFirst_InterviewerIsForbidden()
    {
        var clubId = await ClubAsync();
        var manager = await GrantAsync(clubId, "MANAGER");
        var recruiter = await GrantAsync(clubId, "RECRUITER");
        var interviewer = await GrantAsync(clubId, "INTERVIEWER");
        var first = await CreatedAsync(manager, clubId);
        var second = await CreatedAsync(manager, clubId);
        await PublishedAsync(manager, second);

        foreach (var token in new[] { manager, recruiter })
        {
            var list = await GetArrayAsync(token, $"/api/clubs/{clubId}/campaigns");
            Assert.Equal([second, first], list.Select(c => c.GetProperty("id").GetGuid()));
            var drafts = await GetArrayAsync(token, $"/api/clubs/{clubId}/campaigns?status=DRAFT");
            Assert.Equal([first], drafts.Select(c => c.GetProperty("id").GetGuid()));
            var one = await SendAsync(token, HttpMethod.Get, $"/api/campaigns/{first}");
            Assert.Equal(HttpStatusCode.OK, one.StatusCode);
        }

        await FoundationTests.AssertErrorAsync(
            await SendAsync(interviewer, HttpMethod.Get, $"/api/clubs/{clubId}/campaigns"),
            HttpStatusCode.Forbidden, "CLUB_PERMISSION_REQUIRED");
        await FoundationTests.AssertErrorAsync(
            await SendAsync(interviewer, HttpMethod.Get, $"/api/campaigns/{first}"),
            HttpStatusCode.Forbidden, "CLUB_PERMISSION_REQUIRED");
        await FoundationTests.AssertErrorAsync(
            await SendAsync(manager, HttpMethod.Get, $"/api/campaigns/{Guid.NewGuid()}"),
            HttpStatusCode.NotFound, "CAMPAIGN_NOT_FOUND");
        await FoundationTests.AssertErrorAsync(await _client.GetAsync($"/api/clubs/{clubId}/campaigns"),
            HttpStatusCode.Unauthorized, "UNAUTHORIZED");
    }

    [Fact]
    public async Task Update_Draft_ChangesEverything()
    {
        var clubId = await ClubAsync();
        var manager = await GrantAsync(clubId, "MANAGER");
        var draft = await CreatedAsync(manager, clubId);

        var response = await SendAsync(manager, HttpMethod.Put, $"/api/campaigns/{draft}",
            Body(title: "Tên mới", description: null, open: OpenAt.AddDays(1), close: CloseAt.AddDays(5)));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var stored = await FindAsync(draft);
        Assert.Equal("Tên mới", stored.Title);
        Assert.Null(stored.Description);
        Assert.Equal(OpenAt.AddDays(1), stored.OpenAt);
        Assert.Equal(CloseAt.AddDays(5), stored.CloseAt);
        Assert.True(stored.UpdatedAt >= stored.CreatedAt);
    }

    [Fact]
    public async Task Update_Published_OnlyTitleAndDescription_ScheduleIsLocked_CancelledIsAConflict()
    {
        var clubId = await ClubAsync();
        var manager = await GrantAsync(clubId, "MANAGER");
        var campaign = await CreatedAsync(manager, clubId);
        await PublishedAsync(manager, campaign);

        var rename = await SendAsync(manager, HttpMethod.Put, $"/api/campaigns/{campaign}",
            Body(title: "Tên sau công khai", description: "Mô tả mới"));
        var reschedule = await SendAsync(manager, HttpMethod.Put, $"/api/campaigns/{campaign}",
            Body(close: CloseAt.AddDays(3)));

        Assert.Equal(HttpStatusCode.OK, rename.StatusCode);
        await FoundationTests.AssertErrorAsync(reschedule, HttpStatusCode.Conflict, "CAMPAIGN_SCHEDULE_LOCKED");
        var stored = await FindAsync(campaign);
        Assert.Equal("Tên sau công khai", stored.Title);
        Assert.Equal(CloseAt, stored.CloseAt);

        await CancelledAsync(manager, campaign);
        await FoundationTests.AssertErrorAsync(
            await SendAsync(manager, HttpMethod.Put, $"/api/campaigns/{campaign}", Body(title: "Sau khi hủy")),
            HttpStatusCode.Conflict, "CAMPAIGN_CANCELLED");
        Assert.Equal("Tên sau công khai", (await FindAsync(campaign)).Title);
    }

    [Fact]
    public async Task Lifecycle_DraftPublishedClosed_WrongStepsAreConflicts()
    {
        var clubId = await ClubAsync();
        var manager = await GrantAsync(clubId, "MANAGER");
        var campaign = await CreatedAsync(manager, clubId);

        await FoundationTests.AssertErrorAsync(
            await SendAsync(manager, HttpMethod.Post, $"/api/campaigns/{campaign}/close"),
            HttpStatusCode.Conflict, "CAMPAIGN_INVALID_TRANSITION");

        var published = await SendAsync(manager, HttpMethod.Post, $"/api/campaigns/{campaign}/publish");
        Assert.Equal(HttpStatusCode.OK, published.StatusCode);
        var body = await published.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("PUBLISHED", body.GetProperty("status").GetString());
        Assert.True(body.GetProperty("isAcceptingApplications").GetBoolean());
        await FoundationTests.AssertErrorAsync(
            await SendAsync(manager, HttpMethod.Post, $"/api/campaigns/{campaign}/publish"),
            HttpStatusCode.Conflict, "CAMPAIGN_INVALID_TRANSITION");

        var closed = await SendAsync(manager, HttpMethod.Post, $"/api/campaigns/{campaign}/close");
        Assert.Equal(HttpStatusCode.OK, closed.StatusCode);
        var closedBody = await closed.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("CLOSED", closedBody.GetProperty("status").GetString());
        Assert.False(closedBody.GetProperty("isAcceptingApplications").GetBoolean());
        await FoundationTests.AssertErrorAsync(
            await SendAsync(manager, HttpMethod.Post, $"/api/campaigns/{campaign}/publish"),
            HttpStatusCode.Conflict, "CAMPAIGN_INVALID_TRANSITION");
        Assert.Equal(CampaignStatus.Closed, (await FindAsync(campaign)).Status);
    }

    [Fact]
    public async Task Publish_AfterTheCloseTime_IsAConflict()
    {
        var clubId = await ClubAsync();
        var manager = await GrantAsync(clubId, "MANAGER");
        var campaign = await CreatedAsync(manager, clubId);
        await ExecuteAsync($"""
            UPDATE "RecruitmentCampaigns" SET "OpenAt" = now() - interval '3 days', "CloseAt" = now() - interval '1 day'
             WHERE "Id" = {campaign}
            """);

        var response = await SendAsync(manager, HttpMethod.Post, $"/api/campaigns/{campaign}/publish");

        await FoundationTests.AssertErrorAsync(response, HttpStatusCode.Conflict, "CAMPAIGN_ENDED");
        Assert.Equal(CampaignStatus.Draft, (await FindAsync(campaign)).Status);
    }

    [Fact]
    public async Task Cancel_FromAnyState_IsIdempotent_AndCannotBePublishedAgain()
    {
        var clubId = await ClubAsync();
        var manager = await GrantAsync(clubId, "MANAGER");
        var draft = await CreatedAsync(manager, clubId);
        var published = await CreatedAsync(manager, clubId);
        await PublishedAsync(manager, published);
        var closed = await CreatedAsync(manager, clubId);
        await PublishedAsync(manager, closed);
        Assert.Equal(HttpStatusCode.OK,
            (await SendAsync(manager, HttpMethod.Post, $"/api/campaigns/{closed}/close")).StatusCode);

        foreach (var id in new[] { draft, published, closed })
        {
            await CancelledAsync(manager, id);
            await CancelledAsync(manager, id);
            Assert.Equal(CampaignStatus.Cancelled, (await FindAsync(id)).Status);
            await FoundationTests.AssertErrorAsync(
                await SendAsync(manager, HttpMethod.Post, $"/api/campaigns/{id}/publish"),
                HttpStatusCode.Conflict, "CAMPAIGN_INVALID_TRANSITION");
        }

        await FoundationTests.AssertErrorAsync(
            await SendAsync(manager, HttpMethod.Post, $"/api/campaigns/{Guid.NewGuid()}/cancel"),
            HttpStatusCode.NotFound, "CAMPAIGN_NOT_FOUND");
    }

    [Fact]
    public async Task Publish_InParallel_OnlyOneWins()
    {
        var clubId = await ClubAsync();
        var manager = await GrantAsync(clubId, "MANAGER");
        var campaign = await CreatedAsync(manager, clubId);

        var responses = await Task.WhenAll(Enumerable.Range(0, 6)
            .Select(_ => SendAsync(manager, HttpMethod.Post, $"/api/campaigns/{campaign}/publish")));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        foreach (var response in responses.Where(r => r.StatusCode != HttpStatusCode.OK))
        {
            await FoundationTests.AssertErrorAsync(response, HttpStatusCode.Conflict, "CAMPAIGN_INVALID_TRANSITION");
        }
    }

    [Fact]
    public async Task Public_ListsOnlyPublishedOrClosedCampaignsOfActiveClubs_WithoutInternalData()
    {
        var clubId = await ClubAsync();
        var manager = await GrantAsync(clubId, "MANAGER");
        var draft = await CreatedAsync(manager, clubId);
        var open = await CreatedAsync(manager, clubId);
        await PublishedAsync(manager, open);
        var closed = await CreatedAsync(manager, clubId);
        await PublishedAsync(manager, closed);
        await SendAsync(manager, HttpMethod.Post, $"/api/campaigns/{closed}/close");
        var cancelled = await CreatedAsync(manager, clubId);
        await PublishedAsync(manager, cancelled);
        await CancelledAsync(manager, cancelled);
        var inactiveClub = await ClubAsync(isActive: false);
        var hidden = await SeedPublishedAsync(inactiveClub);

        var list = await PublicArrayAsync($"/api/public/campaigns?clubId={clubId}");

        Assert.Equal([open, closed], list.Select(c => c.GetProperty("id").GetGuid()).Order());
        var item = list.Single(c => c.GetProperty("id").GetGuid() == open);
        Assert.Equal("PUBLISHED", item.GetProperty("status").GetString());
        Assert.True(item.GetProperty("isAcceptingApplications").GetBoolean());
        Assert.Equal("CLB T6", item.GetProperty("clubName").GetString());
        Assert.Equal(2, item.GetProperty("rounds").GetArrayLength());
        foreach (var internalField in new[] { "createdBy", "applicationCount", "createdAt", "updatedAt" })
        {
            Assert.False(item.TryGetProperty(internalField, out _), $"{internalField} must not be public");
        }

        Assert.DoesNotContain(await PublicArrayAsync("/api/public/campaigns"),
            c => c.GetProperty("id").GetGuid() is var id && (id == draft || id == cancelled || id == hidden));

        var one = await _client.GetAsync($"/api/public/campaigns/{open}");
        Assert.Equal(HttpStatusCode.OK, one.StatusCode);
        Assert.False((await one.Content.ReadFromJsonAsync<JsonElement>()).TryGetProperty("createdBy", out _));
        foreach (var id in new[] { draft, cancelled, hidden, Guid.NewGuid() })
        {
            await FoundationTests.AssertErrorAsync(await _client.GetAsync($"/api/public/campaigns/{id}"),
                HttpStatusCode.NotFound, "CAMPAIGN_NOT_FOUND");
        }
    }

    [Fact]
    public async Task Update_ClosedOrExpired_CanRenameWithTheSameOrNoSchedule_EvenWithMicrosecondsStored()
    {
        var clubId = await ClubAsync();
        var manager = await GrantAsync(clubId, "MANAGER");
        var campaign = await CreatedAsync(manager, clubId);
        await PublishedAsync(manager, campaign);
        Assert.Equal(HttpStatusCode.OK,
            (await SendAsync(manager, HttpMethod.Post, $"/api/campaigns/{campaign}/close")).StatusCode);
        // Closed, and its close time is now in the past, stored with microseconds.
        await ExecuteAsync($"""
            UPDATE "RecruitmentCampaigns"
               SET "OpenAt" = TIMESTAMPTZ '2026-01-01 08:00:00.123456+00', "CloseAt" = TIMESTAMPTZ '2026-01-05 08:00:00.654321+00'
             WHERE "Id" = {campaign}
            """);

        var sameScheduleInMilliseconds = await SendAsync(manager, HttpMethod.Put, $"/api/campaigns/{campaign}", new
        {
            title = "Đổi tên sau khi đóng", description = "Mô tả",
            openAt = "2026-01-01T08:00:00.123Z", closeAt = "2026-01-05T08:00:00.654Z"
        });
        var noSchedule = await SendAsync(manager, HttpMethod.Put, $"/api/campaigns/{campaign}",
            new { title = "Đổi tên lần hai", description = (string?)null });
        var moved = await SendAsync(manager, HttpMethod.Put, $"/api/campaigns/{campaign}", new
        {
            title = "Dời lịch", openAt = "2026-01-01T08:00:00.123Z", closeAt = "2026-01-06T08:00:00Z"
        });

        Assert.Equal(HttpStatusCode.OK, sameScheduleInMilliseconds.StatusCode);
        Assert.Equal(HttpStatusCode.OK, noSchedule.StatusCode);
        await FoundationTests.AssertErrorAsync(moved, HttpStatusCode.Conflict, "CAMPAIGN_SCHEDULE_LOCKED");
        var stored = await FindAsync(campaign);
        Assert.Equal("Đổi tên lần hai", stored.Title);
        Assert.Equal(CampaignStatus.Closed, stored.Status);
    }

    private static string NewEmail() => $"staff.{Guid.NewGuid():N}@gmail.com";

    private static object Body(string? title = "Đợt tuyển nháp", string? description = "Mô tả đợt tuyển",
        DateTime? open = null, DateTime? close = null) =>
        new { title, description, openAt = open ?? OpenAt, closeAt = close ?? CloseAt };

    private async Task<Guid> ClubAsync(bool isActive = true)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var club = new Club
        {
            Id = Guid.CreateVersion7(), Slug = $"clb-{Guid.NewGuid():N}", Name = "CLB T6", IsActive = isActive,
            CreatedAt = DateTime.UtcNow
        };
        db.Add(club);
        await db.SaveChangesAsync();
        return club.Id;
    }

    private async Task<Guid> SeedPublishedAsync(Guid clubId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var campaign = new RecruitmentCampaign
        {
            Id = Guid.CreateVersion7(), ClubId = clubId, Title = "Đợt của CLB ngừng hoạt động",
            Status = CampaignStatus.Published, OpenAt = OpenAt, CloseAt = CloseAt,
            CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow
        };
        db.Add(campaign);
        await db.SaveChangesAsync();
        return campaign.Id;
    }

    private async Task<Guid> CreatedAsync(string token, Guid clubId)
    {
        var response = await SendAsync(token, HttpMethod.Post, $"/api/clubs/{clubId}/campaigns", Body());
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private async Task PublishedAsync(string token, Guid campaignId) =>
        Assert.Equal(HttpStatusCode.OK,
            (await SendAsync(token, HttpMethod.Post, $"/api/campaigns/{campaignId}/publish")).StatusCode);

    private async Task CancelledAsync(string token, Guid campaignId) =>
        Assert.Equal(HttpStatusCode.NoContent,
            (await SendAsync(token, HttpMethod.Post, $"/api/campaigns/{campaignId}/cancel")).StatusCode);

    private async Task<string> GrantAsync(Guid clubId, string role, string? email = null)
    {
        email ??= NewEmail();
        var admin = await LoginAsync(ApiFactory.SystemAdminEmail);
        var response = role == "MANAGER"
            ? await SendAsync(admin, HttpMethod.Post, $"/api/admin/clubs/{clubId}/managers", new { email })
            : await SendAsync(admin, HttpMethod.Post, $"/api/clubs/{clubId}/staff", new { email, role });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await LoginAsync(email);
    }

    private async Task<JsonElement[]> GetArrayAsync(string token, string url)
    {
        var response = await SendAsync(token, HttpMethod.Get, url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement[]>())!;
    }

    private async Task<JsonElement[]> PublicArrayAsync(string url)
    {
        var response = await _client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement[]>())!;
    }

    private async Task<RecruitmentCampaign> FindAsync(Guid campaignId)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().RecruitmentCampaigns.AsNoTracking()
            .SingleAsync(c => c.Id == campaignId);
    }

    private async Task<int> CampaignCountAsync(Guid clubId)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().RecruitmentCampaigns
            .CountAsync(c => c.ClubId == clubId);
    }

    private async Task<int> RoundCountAsync(Guid campaignId)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().CampaignRounds
            .CountAsync(r => r.CampaignId == campaignId);
    }

    private async Task ExecuteAsync(FormattableString sql)
    {
        using var scope = factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.ExecuteSqlAsync(sql);
    }

    private async Task<string> LoginAsync(string email)
    {
        var response = await _client.PostAsJsonAsync("/api/dev/login", new { email });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString()!;
    }

    private Task<HttpResponseMessage> SendAsync(string token, HttpMethod method, string url, object? body = null)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return _client.SendAsync(request);
    }
}
