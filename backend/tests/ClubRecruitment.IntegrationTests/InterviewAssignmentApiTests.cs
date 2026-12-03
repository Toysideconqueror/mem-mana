using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ClubRecruitment.Domain.Entities.Assignments;
using ClubRecruitment.Domain.Entities.Campaigns;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ClubRecruitment.IntegrationTests;

/// <summary>T13: a CLUB_MANAGER assigns INTERVIEWER permissions to slots without time conflicts; interviewers see their schedule.</summary>
public sealed class InterviewAssignmentApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly DateTime Day = DateTime.UtcNow.Date.AddDays(12);

    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Assign_InterviewerOfTheClub_ReturnsTheActiveAssignment()
    {
        var c = await ClubAsync();
        var managerEmail = NewEmail();
        var manager = await GrantAsync(c.ClubId, "MANAGER", managerEmail);
        var interviewer = await PermissionAsync(c.ClubId, "INTERVIEWER");
        var slotId = await SlotAsync(manager, c.CampaignId, 9);

        var response = await AssignAsync(manager, slotId, interviewer.Id);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(slotId, body.GetProperty("slotId").GetGuid());
        Assert.Equal(interviewer.Id, body.GetProperty("permissionId").GetGuid());
        Assert.Equal(interviewer.Email, body.GetProperty("interviewerEmail").GetString());
        Assert.Equal("ACTIVE", body.GetProperty("status").GetString());
        Assert.Equal(managerEmail, body.GetProperty("assignedBy").GetString());
    }

    [Theory]
    [InlineData("RECRUITER_PERMISSION")]
    [InlineData("REVOKED_INTERVIEWER")]
    [InlineData("OTHER_CLUB_INTERVIEWER")]
    [InlineData("UNKNOWN")]
    public async Task Assign_PermissionThatIsNotAnActiveInterviewerOfTheClub_IsRefused(string kind)
    {
        var c = await ClubAsync();
        var other = await ClubAsync();
        var manager = await GrantAsync(c.ClubId, "MANAGER");
        var slotId = await SlotAsync(manager, c.CampaignId, 9);
        var permissionId = kind switch
        {
            "RECRUITER_PERMISSION" => (await PermissionAsync(c.ClubId, "RECRUITER")).Id,
            "OTHER_CLUB_INTERVIEWER" => (await PermissionAsync(other.ClubId, "INTERVIEWER")).Id,
            "UNKNOWN" => Guid.NewGuid(),
            _ => await RevokedAsync((await PermissionAsync(c.ClubId, "INTERVIEWER")).Id)
        };

        var response = await AssignAsync(manager, slotId, permissionId);

        await FoundationTests.AssertErrorAsync(response, HttpStatusCode.BadRequest, "INTERVIEWER_PERMISSION_INVALID");
        Assert.Equal(0, await CountAsync(slotId));
    }

    [Fact]
    public async Task Assign_MissingPermissionId_IsAValidationError()
    {
        var c = await ClubAsync();
        var manager = await GrantAsync(c.ClubId, "MANAGER");
        var slotId = await SlotAsync(manager, c.CampaignId, 9);

        var response = await SendAsync(manager, HttpMethod.Post, $"/api/slots/{slotId}/assignments", new { });

        await FoundationTests.AssertErrorAsync(response, HttpStatusCode.BadRequest, "VALIDATION_ERROR");
    }

    [Fact]
    public async Task Assign_SamePersonTwiceToTheSlot_IsAConflict_AfterCancelItCanBeAssignedAgain()
    {
        var c = await ClubAsync();
        var manager = await GrantAsync(c.ClubId, "MANAGER");
        var interviewer = await PermissionAsync(c.ClubId, "INTERVIEWER");
        var slotId = await SlotAsync(manager, c.CampaignId, 9);
        var first = await AssignedAsync(manager, slotId, interviewer.Id);

        var again = await AssignAsync(manager, slotId, interviewer.Id);
        await FoundationTests.AssertErrorAsync(again, HttpStatusCode.Conflict, "ALREADY_ASSIGNED");

        Assert.Equal(HttpStatusCode.NoContent, (await CancelAsync(manager, first)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await AssignAsync(manager, slotId, interviewer.Id)).StatusCode);
    }

    [Fact]
    public async Task Assign_OverlappingSlot_IsATimeConflict_EvenInAnotherClub()
    {
        var c = await ClubAsync();
        var other = await ClubAsync();
        var manager = await GrantAsync(c.ClubId, "MANAGER");
        var otherManager = await GrantAsync(other.ClubId, "MANAGER");
        var email = NewEmail();
        var here = await PermissionAsync(c.ClubId, "INTERVIEWER", email);
        var there = await PermissionAsync(other.ClubId, "INTERVIEWER", email);
        var busy = await SlotAsync(manager, c.CampaignId, 9, 60);
        await AssignedAsync(manager, busy, here.Id);
        var overlapping = await SlotAsync(otherManager, other.CampaignId, 9, 30, startMinute: 30);
        var adjacent = await SlotAsync(otherManager, other.CampaignId, 10);

        var conflict = await AssignAsync(otherManager, overlapping, there.Id);
        var next = await AssignAsync(otherManager, adjacent, there.Id);

        var error = await FoundationTests.AssertErrorAsync(conflict, HttpStatusCode.Conflict, "INTERVIEWER_TIME_CONFLICT");
        Assert.Equal(busy, error.GetProperty("details").GetProperty("conflictingSlotId").GetGuid());
        Assert.Equal(HttpStatusCode.Created, next.StatusCode);
    }

    [Fact]
    public async Task Assign_CancelledAssignmentOrCancelledSlot_DoesNotBlockTheTime()
    {
        var c = await ClubAsync();
        var manager = await GrantAsync(c.ClubId, "MANAGER");
        var interviewer = await PermissionAsync(c.ClubId, "INTERVIEWER");
        var a = await SlotAsync(manager, c.CampaignId, 13);
        var b = await SlotAsync(manager, c.CampaignId, 13);
        var d = await SlotAsync(manager, c.CampaignId, 13);
        await CancelAsync(manager, await AssignedAsync(manager, a, interviewer.Id));
        await AssignedAsync(manager, b, interviewer.Id);
        await SendAsync(manager, HttpMethod.Post, $"/api/slots/{b}/cancel");

        Assert.Equal(HttpStatusCode.Created, (await AssignAsync(manager, d, interviewer.Id)).StatusCode);
    }

    [Fact]
    public async Task Assign_InParallelToOverlappingSlots_OnlyOneWins()
    {
        var c = await ClubAsync();
        var manager = await GrantAsync(c.ClubId, "MANAGER");
        var slots = new List<Guid>();
        for (var i = 0; i < 8; i++)
        {
            // [15:00+5i, 15:45+5i): every pair overlaps.
            slots.Add(await SlotAsync(manager, c.CampaignId, 15, 45, startMinute: i * 5));
        }

        // Several rounds (a fresh interviewer each) so a missing lock loses the race reliably.
        for (var round = 0; round < 5; round++)
        {
            var interviewer = await PermissionAsync(c.ClubId, "INTERVIEWER");
            var responses = await Task.WhenAll(slots.Select(slot => AssignAsync(manager, slot, interviewer.Id)));

            Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
            foreach (var response in responses.Where(r => r.StatusCode != HttpStatusCode.Created))
            {
                await FoundationTests.AssertErrorAsync(response, HttpStatusCode.Conflict, "INTERVIEWER_TIME_CONFLICT");
            }
        }
    }

    [Theory]
    [InlineData("RECRUITER")]
    [InlineData("INTERVIEWER")]
    [InlineData("OTHER_CLUB_MANAGER")]
    public async Task AssignOrCancel_WithoutManagerRole_IsForbidden(string who)
    {
        var c = await ClubAsync();
        var other = await ClubAsync();
        var manager = await GrantAsync(c.ClubId, "MANAGER");
        var interviewer = await PermissionAsync(c.ClubId, "INTERVIEWER");
        var slotId = await SlotAsync(manager, c.CampaignId, 9);
        var assignmentId = await AssignedAsync(manager, slotId, interviewer.Id);
        var token = who == "OTHER_CLUB_MANAGER" ? await GrantAsync(other.ClubId, "MANAGER") : await GrantAsync(c.ClubId, who);

        var assign = await AssignAsync(token, await SlotAsync(manager, c.CampaignId, 11), interviewer.Id);
        var cancel = await CancelAsync(token, assignmentId);

        await FoundationTests.AssertErrorAsync(assign, HttpStatusCode.Forbidden, "CLUB_PERMISSION_REQUIRED");
        await FoundationTests.AssertErrorAsync(cancel, HttpStatusCode.Forbidden, "CLUB_PERMISSION_REQUIRED");
    }

    [Fact]
    public async Task Assign_UnknownSlot_IsNotFound_CancelledSlot_IsAConflict_UnknownAssignment_IsNotFound()
    {
        var c = await ClubAsync();
        var manager = await GrantAsync(c.ClubId, "MANAGER");
        var interviewer = await PermissionAsync(c.ClubId, "INTERVIEWER");
        var slotId = await SlotAsync(manager, c.CampaignId, 9);
        await SendAsync(manager, HttpMethod.Post, $"/api/slots/{slotId}/cancel");

        var unknown = await AssignAsync(manager, Guid.NewGuid(), interviewer.Id);
        var cancelled = await AssignAsync(manager, slotId, interviewer.Id);
        var unknownAssignment = await CancelAsync(manager, Guid.NewGuid());

        await FoundationTests.AssertErrorAsync(unknown, HttpStatusCode.NotFound, "SLOT_NOT_FOUND");
        await FoundationTests.AssertErrorAsync(cancelled, HttpStatusCode.Conflict, "SLOT_CANCELLED");
        await FoundationTests.AssertErrorAsync(unknownAssignment, HttpStatusCode.NotFound, "ASSIGNMENT_NOT_FOUND");
    }

    [Fact]
    public async Task Cancel_IsSoft_RecordsWhoAndWhen_AndIsIdempotent()
    {
        var c = await ClubAsync();
        var managerEmail = NewEmail();
        var manager = await GrantAsync(c.ClubId, "MANAGER", managerEmail);
        var interviewer = await PermissionAsync(c.ClubId, "INTERVIEWER");
        var assignmentId = await AssignedAsync(manager, await SlotAsync(manager, c.CampaignId, 9), interviewer.Id);

        var first = await CancelAsync(manager, assignmentId);
        var cancelledAt = (await FindAsync(assignmentId)).CancelledAt;
        var second = await CancelAsync(manager, assignmentId);

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, second.StatusCode);
        var row = await FindAsync(assignmentId);
        Assert.Equal(AssignmentStatus.Cancelled, row.Status);
        Assert.Equal(managerEmail, row.CancelledBy);
        Assert.Equal(cancelledAt, row.CancelledAt);
    }

    [Fact]
    public async Task ListForSlot_ManagerAndRecruiterSeeAssignments_InterviewerDoesNot()
    {
        var c = await ClubAsync();
        var manager = await GrantAsync(c.ClubId, "MANAGER");
        var slotId = await SlotAsync(manager, c.CampaignId, 9);
        var kept = await AssignedAsync(manager, slotId, (await PermissionAsync(c.ClubId, "INTERVIEWER")).Id);
        await CancelAsync(manager, await AssignedAsync(manager, slotId, (await PermissionAsync(c.ClubId, "INTERVIEWER")).Id));

        var recruiter = await SendAsync(await GrantAsync(c.ClubId, "RECRUITER"), HttpMethod.Get, $"/api/slots/{slotId}/assignments");
        var interviewer = await SendAsync(await GrantAsync(c.ClubId, "INTERVIEWER"), HttpMethod.Get, $"/api/slots/{slotId}/assignments");

        Assert.Equal(HttpStatusCode.OK, recruiter.StatusCode);
        var list = await recruiter.Content.ReadFromJsonAsync<JsonElement[]>();
        Assert.Equal(2, list!.Length);
        Assert.Equal(kept, list.Single(a => a.GetProperty("status").GetString() == "ACTIVE").GetProperty("id").GetGuid());
        await FoundationTests.AssertErrorAsync(interviewer, HttpStatusCode.Forbidden, "CLUB_PERMISSION_REQUIRED");
    }

    [Fact]
    public async Task MySchedule_ShowsOnlyMyActiveAssignmentsInTheRange_ByStartTime()
    {
        var c = await ClubAsync();
        var manager = await GrantAsync(c.ClubId, "MANAGER");
        var email = NewEmail();
        var me = await PermissionAsync(c.ClubId, "INTERVIEWER", email);
        var someoneElse = await PermissionAsync(c.ClubId, "INTERVIEWER");
        var late = await SlotAsync(manager, c.CampaignId, 16);
        var early = await SlotAsync(manager, c.CampaignId, 8);
        var cancelledOne = await SlotAsync(manager, c.CampaignId, 12);
        var outside = await SlotAsync(manager, c.CampaignId, 8, dayOffset: 40);
        var lateAssignment = await AssignedAsync(manager, late, me.Id);
        await AssignedAsync(manager, early, me.Id);
        await CancelAsync(manager, await AssignedAsync(manager, cancelledOne, me.Id));
        await AssignedAsync(manager, outside, me.Id);
        await AssignedAsync(manager, await SlotAsync(manager, c.CampaignId, 10), someoneElse.Id);
        var token = await LoginAsync(email);

        var schedule = await ScheduleAsync(token, $"?from={Iso(Day)}&to={Iso(Day.AddDays(1))}");

        Assert.Equal([early, late], schedule.Select(s => s.GetProperty("slotId").GetGuid()));
        var item = schedule[1];
        Assert.Equal(lateAssignment, item.GetProperty("assignmentId").GetGuid());
        Assert.Equal(c.CampaignId, item.GetProperty("campaignId").GetGuid());
        Assert.Equal("Đợt tuyển T13", item.GetProperty("campaignTitle").GetString());
        Assert.Equal(c.ClubId, item.GetProperty("clubId").GetGuid());
        Assert.Equal("IN_PERSON", item.GetProperty("mode").GetString());
        Assert.Equal("Phòng C303", item.GetProperty("location").GetString());
    }

    [Fact]
    public async Task MySchedule_AfterThePermissionIsRevoked_IsEmpty()
    {
        var c = await ClubAsync();
        var manager = await GrantAsync(c.ClubId, "MANAGER");
        var email = NewEmail();
        var me = await PermissionAsync(c.ClubId, "INTERVIEWER", email);
        await AssignedAsync(manager, await SlotAsync(manager, c.CampaignId, 9), me.Id);
        var token = await LoginAsync(email);
        Assert.Single(await ScheduleAsync(token, $"?from={Iso(Day)}&to={Iso(Day.AddDays(1))}"));

        await RevokedAsync(me.Id);

        Assert.Empty(await ScheduleAsync(token, $"?from={Iso(Day)}&to={Iso(Day.AddDays(1))}"));
    }

    [Theory]
    [InlineData(0, -1)]
    [InlineData(0, 91)]
    public async Task MySchedule_InvalidRange_IsAValidationError(int fromDays, int toDays)
    {
        var token = await LoginAsync(NewEmail());

        var response = await SendAsync(token, HttpMethod.Get,
            $"/api/me/schedule?from={Iso(Day.AddDays(fromDays))}&to={Iso(Day.AddDays(toDays))}");

        await FoundationTests.AssertErrorAsync(response, HttpStatusCode.BadRequest, "VALIDATION_ERROR");
    }

    [Fact]
    public async Task MySchedule_WithoutToken_IsUnauthorized_WithoutAssignments_IsEmpty()
    {
        var anonymous = await _client.GetAsync("/api/me/schedule");

        await FoundationTests.AssertErrorAsync(anonymous, HttpStatusCode.Unauthorized, "UNAUTHORIZED");
        Assert.Empty(await ScheduleAsync(await LoginAsync(NewEmail()), ""));
    }

    [Fact]
    public async Task CancelledCampaignOrRevokedPermission_DoesNotBlockTheTime_NorShowInTheSchedule()
    {
        var email = NewEmail();
        var cancelledClub = await ClubAsync();
        var revokedClub = await ClubAsync();
        var target = await ClubAsync();
        var cancelledManager = await GrantAsync(cancelledClub.ClubId, "MANAGER");
        var revokedManager = await GrantAsync(revokedClub.ClubId, "MANAGER");
        var targetManager = await GrantAsync(target.ClubId, "MANAGER");
        var inCancelled = await PermissionAsync(cancelledClub.ClubId, "INTERVIEWER", email);
        var inRevoked = await PermissionAsync(revokedClub.ClubId, "INTERVIEWER", email);
        var inTarget = await PermissionAsync(target.ClubId, "INTERVIEWER", email);
        await AssignedAsync(cancelledManager, await SlotAsync(cancelledManager, cancelledClub.CampaignId, 9, dayOffset: 3),
            inCancelled.Id);
        await AssignedAsync(revokedManager, await SlotAsync(revokedManager, revokedClub.CampaignId, 9, dayOffset: 4),
            inRevoked.Id);

        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(cancelledManager, HttpMethod.Post,
            $"/api/campaigns/{cancelledClub.CampaignId}/cancel")).StatusCode);
        await RevokedAsync(inRevoked.Id);

        var sameTimeAsCancelled = await AssignAsync(targetManager,
            await SlotAsync(targetManager, target.CampaignId, 9, dayOffset: 3), inTarget.Id);
        var sameTimeAsRevoked = await AssignAsync(targetManager,
            await SlotAsync(targetManager, target.CampaignId, 9, dayOffset: 4), inTarget.Id);
        var schedule = await ScheduleAsync(await LoginAsync(email), $"?from={Iso(Day)}&to={Iso(Day.AddDays(10))}");

        Assert.Equal(HttpStatusCode.Created, sameTimeAsCancelled.StatusCode);
        Assert.Equal(HttpStatusCode.Created, sameTimeAsRevoked.StatusCode);
        Assert.Equal(2, schedule.Length);
        Assert.All(schedule, item => Assert.Equal(target.CampaignId, item.GetProperty("campaignId").GetGuid()));
    }

    private static string NewEmail() => $"staff.{Guid.NewGuid():N}@gmail.com";

    private static string Iso(DateTime value) => Uri.EscapeDataString(value.ToString("yyyy-MM-ddTHH:mm:ssZ"));

    private async Task<(Guid ClubId, Guid CampaignId)> ClubAsync()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var club = new Club { Id = Guid.CreateVersion7(), Slug = $"clb-{Guid.NewGuid():N}", Name = "CLB T13", CreatedAt = DateTime.UtcNow };
        var campaign = new RecruitmentCampaign
        {
            Id = Guid.CreateVersion7(),
            ClubId = club.Id,
            Title = "Đợt tuyển T13",
            Status = CampaignStatus.Published,
            OpenAt = DateTime.UtcNow.AddDays(-1),
            CloseAt = DateTime.UtcNow.AddDays(30),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.AddRange(club, campaign);
        await db.SaveChangesAsync();
        return (club.Id, campaign.Id);
    }

    /// <summary>Grants through the T4 API and returns a token for that person.</summary>
    private async Task<string> GrantAsync(Guid clubId, string role, string? email = null)
    {
        email ??= NewEmail();
        await PermissionAsync(clubId, role, email);
        return await LoginAsync(email);
    }

    private async Task<(Guid Id, string Email)> PermissionAsync(Guid clubId, string role, string? email = null)
    {
        email ??= NewEmail();
        var admin = await LoginAsync(ApiFactory.SystemAdminEmail);
        var response = role == "MANAGER"
            ? await SendAsync(admin, HttpMethod.Post, $"/api/admin/clubs/{clubId}/managers", new { email })
            : await SendAsync(admin, HttpMethod.Post, $"/api/clubs/{clubId}/staff", new { email, role });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return ((await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid(), email);
    }

    private async Task<Guid> RevokedAsync(Guid permissionId)
    {
        var admin = await LoginAsync(ApiFactory.SystemAdminEmail);
        Assert.Equal(HttpStatusCode.NoContent,
            (await SendAsync(admin, HttpMethod.Post, $"/api/staff-permissions/{permissionId}/revoke")).StatusCode);
        return permissionId;
    }

    private async Task<Guid> SlotAsync(string token, Guid campaignId, int hour, int minutes = 60, int startMinute = 0,
        int dayOffset = 0)
    {
        var start = Day.AddDays(dayOffset).AddHours(hour).AddMinutes(startMinute);
        var response = await SendAsync(token, HttpMethod.Post, $"/api/campaigns/{campaignId}/slots", new
        {
            startAt = start, endAt = start.AddMinutes(minutes), capacity = 3, mode = "IN_PERSON", location = "Phòng C303"
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private Task<HttpResponseMessage> AssignAsync(string token, Guid slotId, Guid permissionId) =>
        SendAsync(token, HttpMethod.Post, $"/api/slots/{slotId}/assignments", new { permissionId });

    private async Task<Guid> AssignedAsync(string token, Guid slotId, Guid permissionId)
    {
        var response = await AssignAsync(token, slotId, permissionId);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private Task<HttpResponseMessage> CancelAsync(string token, Guid assignmentId) =>
        SendAsync(token, HttpMethod.Post, $"/api/assignments/{assignmentId}/cancel");

    private async Task<JsonElement[]> ScheduleAsync(string token, string query)
    {
        var response = await SendAsync(token, HttpMethod.Get, $"/api/me/schedule{query}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement[]>())!;
    }

    private async Task<InterviewAssignment> FindAsync(Guid assignmentId)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().InterviewAssignments.AsNoTracking()
            .SingleAsync(a => a.Id == assignmentId);
    }

    private async Task<int> CountAsync(Guid slotId)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().InterviewAssignments.CountAsync(a => a.SlotId == slotId);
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
