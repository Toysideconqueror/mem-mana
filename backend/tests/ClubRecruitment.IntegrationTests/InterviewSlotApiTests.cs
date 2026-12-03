using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ClubRecruitment.Application.DTOs.Slots;
using ClubRecruitment.Application.Services;
using ClubRecruitment.Domain.Entities.Campaigns;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Entities.Slots;
using ClubRecruitment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ClubRecruitment.IntegrationTests;

/// <summary>T12: CLUB_MANAGER creates, edits and soft-cancels interview slots; RECRUITER can read them.</summary>
public sealed class InterviewSlotApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly DateTime Start = DateTime.UtcNow.Date.AddDays(10).AddHours(2);

    private readonly HttpClient _client = factory.CreateClient();

    public static TheoryData<string, string> Routes => new()
    {
        { "GET", $"/api/campaigns/{Guid.NewGuid()}/slots" },
        { "POST", $"/api/campaigns/{Guid.NewGuid()}/slots" },
        { "PUT", $"/api/slots/{Guid.NewGuid()}" },
        { "POST", $"/api/slots/{Guid.NewGuid()}/cancel" }
    };

    [Theory]
    [MemberData(nameof(Routes))]
    public async Task EveryRoute_WithoutToken_IsUnauthorized(string method, string url)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), url) { Content = JsonContent.Create(Body()) };

        await FoundationTests.AssertErrorAsync(await _client.SendAsync(request), HttpStatusCode.Unauthorized, "UNAUTHORIZED");
    }

    [Fact]
    public async Task Create_ByManager_ReturnsTheActiveSlot()
    {
        var (_, campaignId) = await CreateCampaignAsync();
        var managerEmail = NewEmail();
        var manager = await StaffAsync(await ClubOfAsync(campaignId), managerEmail, "MANAGER");

        var response = await SendAsync(manager, HttpMethod.Post, $"/api/campaigns/{campaignId}/slots",
            Body(location: "  Phòng A101  ", note: "  Mang laptop  "));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var slot = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(campaignId, slot.GetProperty("campaignId").GetGuid());
        Assert.Equal(Start, slot.GetProperty("startAt").GetDateTime().ToUniversalTime());
        Assert.Equal(3, slot.GetProperty("capacity").GetInt32());
        Assert.Equal("IN_PERSON", slot.GetProperty("mode").GetString());
        Assert.Equal("Phòng A101", slot.GetProperty("location").GetString());
        Assert.Equal(JsonValueKind.Null, slot.GetProperty("meetUrl").ValueKind);
        Assert.Equal("Mang laptop", slot.GetProperty("note").GetString());
        Assert.Equal("ACTIVE", slot.GetProperty("status").GetString());
        Assert.Equal(managerEmail, slot.GetProperty("createdBy").GetString());
        Assert.EndsWith("Z", slot.GetProperty("startAt").GetString());
    }

    [Fact]
    public async Task Create_Online_KeepsOnlyTheMeetLink()
    {
        var (clubId, campaignId) = await CreateCampaignAsync();
        var manager = await StaffAsync(clubId, NewEmail(), "MANAGER");

        var response = await SendAsync(manager, HttpMethod.Post, $"/api/campaigns/{campaignId}/slots",
            Body(mode: "ONLINE", location: "ignored", meetUrl: "https://meet.google.com/abc-defg-hij"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var slot = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("ONLINE", slot.GetProperty("mode").GetString());
        Assert.Equal(JsonValueKind.Null, slot.GetProperty("location").ValueKind);
        Assert.Equal("https://meet.google.com/abc-defg-hij", slot.GetProperty("meetUrl").GetString());
    }

    public static TheoryData<string, object> InvalidBodies => new()
    {
        { "endAt", Body(end: Start) },
        { "endAt", Body(end: Start.AddMinutes(-30)) },
        { "startAt", Body(start: DateTime.UtcNow.AddMinutes(-1), end: DateTime.UtcNow.AddMinutes(30)) },
        { "startAt", new { endAt = Start.AddMinutes(30), capacity = 3, mode = "IN_PERSON", location = "A" } },
        { "capacity", Body(capacity: 0) },
        { "capacity", Body(capacity: -1) },
        { "capacity", new { startAt = Start, endAt = Start.AddMinutes(30), mode = "IN_PERSON", location = "A" } },
        { "mode", Body(mode: "OFFLINE") },
        { "mode", Body(mode: null) },
        { "location", Body(location: null) },
        { "location", Body(location: "   ") },
        { "location", Body(location: new string('a', 301)) },
        { "meetUrl", Body(mode: "ONLINE", meetUrl: null) },
        { "meetUrl", Body(mode: "ONLINE", meetUrl: "http://meet.google.com/abc") },
        { "meetUrl", Body(mode: "ONLINE", meetUrl: "javascript:alert(1)") },
        { "meetUrl", Body(mode: "ONLINE", meetUrl: "https://") },
        { "note", Body(note: new string('a', 1001)) }
    };

    [Theory]
    [MemberData(nameof(InvalidBodies))]
    public async Task Create_InvalidSlot_IsAValidationErrorOnThatField(string field, object body)
    {
        var (clubId, campaignId) = await CreateCampaignAsync();
        var manager = await StaffAsync(clubId, NewEmail(), "MANAGER");

        var response = await SendAsync(manager, HttpMethod.Post, $"/api/campaigns/{campaignId}/slots", body);

        var error = await FoundationTests.AssertErrorAsync(response, HttpStatusCode.BadRequest, "VALIDATION_ERROR");
        Assert.True(error.GetProperty("details").TryGetProperty(field, out _), $"details should name {field}");
        Assert.Equal(0, await CountSlotsAsync(campaignId));
    }

    [Theory]
    [InlineData("RECRUITER")]
    [InlineData("INTERVIEWER")]
    [InlineData("OTHER_CLUB_MANAGER")]
    [InlineData("NONE")]
    public async Task Create_ByAnyoneButManagerOrAdmin_IsForbidden(string who)
    {
        var (clubId, campaignId) = await CreateCampaignAsync();
        var (otherClubId, _) = await CreateCampaignAsync();
        var token = who switch
        {
            "OTHER_CLUB_MANAGER" => await StaffAsync(otherClubId, NewEmail(), "MANAGER"),
            "NONE" => await LoginAsync(NewEmail()),
            _ => await StaffAsync(clubId, NewEmail(), who)
        };

        var response = await SendAsync(token, HttpMethod.Post, $"/api/campaigns/{campaignId}/slots", Body());

        await FoundationTests.AssertErrorAsync(response, HttpStatusCode.Forbidden, "CLUB_PERMISSION_REQUIRED");
    }

    [Fact]
    public async Task Create_UnknownCampaign_IsNotFound_CancelledCampaign_IsAConflict()
    {
        var admin = await LoginAsync(ApiFactory.SystemAdminEmail);
        var (_, cancelledId) = await CreateCampaignAsync(CampaignStatus.Cancelled);

        var unknown = await SendAsync(admin, HttpMethod.Post, $"/api/campaigns/{Guid.NewGuid()}/slots", Body());
        var cancelled = await SendAsync(admin, HttpMethod.Post, $"/api/campaigns/{cancelledId}/slots", Body());

        await FoundationTests.AssertErrorAsync(unknown, HttpStatusCode.NotFound, "CAMPAIGN_NOT_FOUND");
        await FoundationTests.AssertErrorAsync(cancelled, HttpStatusCode.Conflict, "CAMPAIGN_CANCELLED");
    }

    [Fact]
    public async Task List_ManagerAndRecruiterSeeSlotsByStartTime_InterviewerDoesNot()
    {
        var (clubId, campaignId) = await CreateCampaignAsync();
        var (_, otherCampaignId) = await CreateCampaignAsync();
        var manager = await StaffAsync(clubId, NewEmail(), "MANAGER");
        var late = await CreateSlotAsync(manager, campaignId, Body(start: Start.AddHours(5), end: Start.AddHours(6)));
        var early = await CreateSlotAsync(manager, campaignId, Body());
        await CancelAsync(manager, late);
        await CreateSlotAsync(await LoginAsync(ApiFactory.SystemAdminEmail), otherCampaignId, Body());

        var recruiter = await StaffAsync(clubId, NewEmail(), "RECRUITER");
        var all = await ListAsync(recruiter, campaignId);
        var active = await ListAsync(manager, campaignId, "?status=ACTIVE");
        var cancelled = await ListAsync(manager, campaignId, "?status=CANCELLED");
        var interviewer = await SendAsync(await StaffAsync(clubId, NewEmail(), "INTERVIEWER"), HttpMethod.Get,
            $"/api/campaigns/{campaignId}/slots");

        Assert.Equal([early, late], all.Select(s => s.GetProperty("id").GetGuid()));
        Assert.Equal(early, Assert.Single(active).GetProperty("id").GetGuid());
        Assert.Equal(late, Assert.Single(cancelled).GetProperty("id").GetGuid());
        await FoundationTests.AssertErrorAsync(interviewer, HttpStatusCode.Forbidden, "CLUB_PERMISSION_REQUIRED");
    }

    [Fact]
    public async Task Update_ReplacesTheSlot_AndValidatesLikeCreate()
    {
        var (clubId, campaignId) = await CreateCampaignAsync();
        var manager = await StaffAsync(clubId, NewEmail(), "MANAGER");
        var slotId = await CreateSlotAsync(manager, campaignId, Body());

        var response = await SendAsync(manager, HttpMethod.Put, $"/api/slots/{slotId}",
            Body(start: Start.AddDays(1), end: Start.AddDays(1).AddHours(1), capacity: 5, mode: "ONLINE",
                meetUrl: "https://meet.google.com/xyz-abcd-efg"));
        var invalid = await SendAsync(manager, HttpMethod.Put, $"/api/slots/{slotId}", Body(capacity: 0));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var slot = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(5, slot.GetProperty("capacity").GetInt32());
        Assert.Equal("ONLINE", slot.GetProperty("mode").GetString());
        Assert.Equal(JsonValueKind.Null, slot.GetProperty("location").ValueKind);
        await FoundationTests.AssertErrorAsync(invalid, HttpStatusCode.BadRequest, "VALIDATION_ERROR");
        var stored = await FindAsync(slotId);
        Assert.Equal(5, stored.Capacity);
        Assert.True(stored.UpdatedAt > stored.CreatedAt);
    }

    [Fact]
    public async Task Update_ByRecruiter_IsForbidden_UnknownIsNotFound_CancelledIsAConflict()
    {
        var (clubId, campaignId) = await CreateCampaignAsync();
        var manager = await StaffAsync(clubId, NewEmail(), "MANAGER");
        var slotId = await CreateSlotAsync(manager, campaignId, Body());
        var recruiter = await StaffAsync(clubId, NewEmail(), "RECRUITER");

        var forbidden = await SendAsync(recruiter, HttpMethod.Put, $"/api/slots/{slotId}", Body(capacity: 9));
        var unknown = await SendAsync(manager, HttpMethod.Put, $"/api/slots/{Guid.NewGuid()}", Body());
        await CancelAsync(manager, slotId);
        var cancelled = await SendAsync(manager, HttpMethod.Put, $"/api/slots/{slotId}", Body(capacity: 9));

        await FoundationTests.AssertErrorAsync(forbidden, HttpStatusCode.Forbidden, "CLUB_PERMISSION_REQUIRED");
        await FoundationTests.AssertErrorAsync(unknown, HttpStatusCode.NotFound, "SLOT_NOT_FOUND");
        await FoundationTests.AssertErrorAsync(cancelled, HttpStatusCode.Conflict, "SLOT_CANCELLED");
        Assert.Equal(3, (await FindAsync(slotId)).Capacity);
    }

    [Fact]
    public async Task Cancel_IsSoft_RecordsWhoAndWhen_AndIsIdempotent()
    {
        var (clubId, campaignId) = await CreateCampaignAsync();
        var managerEmail = NewEmail();
        var manager = await StaffAsync(clubId, managerEmail, "MANAGER");
        var slotId = await CreateSlotAsync(manager, campaignId, Body());

        var first = await CancelAsync(manager, slotId);
        var cancelledAt = (await FindAsync(slotId)).CancelledAt;
        var second = await CancelAsync(manager, slotId);

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, second.StatusCode);
        var slot = await FindAsync(slotId);
        Assert.Equal(SlotStatus.Cancelled, slot.Status);
        Assert.Equal(managerEmail, slot.CancelledBy);
        Assert.Equal(cancelledAt, slot.CancelledAt);
    }

    [Fact]
    public async Task Cancel_ByRecruiterOrOtherClub_IsForbidden_UnknownIsNotFound()
    {
        var (clubId, campaignId) = await CreateCampaignAsync();
        var (otherClubId, _) = await CreateCampaignAsync();
        var slotId = await CreateSlotAsync(await StaffAsync(clubId, NewEmail(), "MANAGER"), campaignId, Body());

        var recruiter = await CancelAsync(await StaffAsync(clubId, NewEmail(), "RECRUITER"), slotId);
        var otherClub = await CancelAsync(await StaffAsync(otherClubId, NewEmail(), "MANAGER"), slotId);
        var unknown = await CancelAsync(await LoginAsync(ApiFactory.SystemAdminEmail), Guid.NewGuid());

        await FoundationTests.AssertErrorAsync(recruiter, HttpStatusCode.Forbidden, "CLUB_PERMISSION_REQUIRED");
        await FoundationTests.AssertErrorAsync(otherClub, HttpStatusCode.Forbidden, "CLUB_PERMISSION_REQUIRED");
        await FoundationTests.AssertErrorAsync(unknown, HttpStatusCode.NotFound, "SLOT_NOT_FOUND");
        Assert.Equal(SlotStatus.Active, (await FindAsync(slotId)).Status);
    }

    [Fact]
    public async Task RevokedManager_CannotCreateOnTheNextRequest()
    {
        var (clubId, campaignId) = await CreateCampaignAsync();
        var admin = await LoginAsync(ApiFactory.SystemAdminEmail);
        var email = NewEmail();
        var grant = await SendAsync(admin, HttpMethod.Post, $"/api/admin/clubs/{clubId}/managers", new { email });
        var permissionId = (await grant.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var manager = await LoginAsync(email);
        await CreateSlotAsync(manager, campaignId, Body());

        await SendAsync(admin, HttpMethod.Post, $"/api/staff-permissions/{permissionId}/revoke");

        var response = await SendAsync(manager, HttpMethod.Post, $"/api/campaigns/{campaignId}/slots", Body());
        await FoundationTests.AssertErrorAsync(response, HttpStatusCode.Forbidden, "CLUB_PERMISSION_REQUIRED");
    }

    private static object Body(DateTime? start = null, DateTime? end = null, int capacity = 3, string? mode = "IN_PERSON",
        string? location = "Phòng A101", string? meetUrl = null, string? note = null)
    {
        var startAt = start ?? Start;
        return new { startAt, endAt = end ?? startAt.AddMinutes(30), capacity, mode, location, meetUrl, note };
    }

    private static string NewEmail() => $"staff.{Guid.NewGuid():N}@gmail.com";

    private async Task<(Guid ClubId, Guid CampaignId)> CreateCampaignAsync(CampaignStatus status = CampaignStatus.Published)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var club = new Club { Id = Guid.CreateVersion7(), Slug = $"clb-{Guid.NewGuid():N}", Name = "CLB T12", CreatedAt = DateTime.UtcNow };
        var campaign = new RecruitmentCampaign
        {
            Id = Guid.CreateVersion7(),
            ClubId = club.Id,
            Title = "Đợt tuyển T12",
            Status = status,
            OpenAt = DateTime.UtcNow.AddDays(-1),
            CloseAt = DateTime.UtcNow.AddDays(30),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.AddRange(club, campaign);
        await db.SaveChangesAsync();
        return (club.Id, campaign.Id);
    }

    private async Task<Guid> ClubOfAsync(Guid campaignId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.RecruitmentCampaigns.Where(c => c.Id == campaignId).Select(c => c.ClubId).SingleAsync();
    }

    /// <summary>Grants the role through the T4 API and returns a token for that person.</summary>
    private async Task<string> StaffAsync(Guid clubId, string email, string role)
    {
        var admin = await LoginAsync(ApiFactory.SystemAdminEmail);
        var response = role == "MANAGER"
            ? await SendAsync(admin, HttpMethod.Post, $"/api/admin/clubs/{clubId}/managers", new { email })
            : await SendAsync(admin, HttpMethod.Post, $"/api/clubs/{clubId}/staff", new { email, role });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await LoginAsync(email);
    }

    private async Task<Guid> CreateSlotAsync(string token, Guid campaignId, object body)
    {
        var response = await SendAsync(token, HttpMethod.Post, $"/api/campaigns/{campaignId}/slots", body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private Task<HttpResponseMessage> CancelAsync(string token, Guid slotId) =>
        SendAsync(token, HttpMethod.Post, $"/api/slots/{slotId}/cancel");

    private async Task<JsonElement[]> ListAsync(string token, Guid campaignId, string query = "")
    {
        var response = await SendAsync(token, HttpMethod.Get, $"/api/campaigns/{campaignId}/slots{query}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement[]>())!;
    }

    private async Task<InterviewSlot> FindAsync(Guid slotId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.InterviewSlots.AsNoTracking().SingleAsync(s => s.Id == slotId);
    }

    private async Task<int> CountSlotsAsync(Guid campaignId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.InterviewSlots.CountAsync(s => s.CampaignId == campaignId);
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
