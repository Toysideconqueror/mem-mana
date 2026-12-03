using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using ClubRecruitment.API.Controllers;
using ClubRecruitment.Domain.Entities.Campaigns;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ClubRecruitment.IntegrationTests;

/// <summary>
/// Drives the real API through the recruitment flow for round-2 tests (T8, T14–T18, T21): its own club and open
/// campaign, staff grants, applications (status link taken from the recorded email), screening, slots, bookings.
/// </summary>
public sealed partial class RecruitmentFlow
{
    private readonly ApiFactory _factory;

    public RecruitmentFlow(ApiFactory factory)
    {
        _factory = factory;
        Client = SubmitApplicationTests.ClientWith(factory, Emails);
    }

    public RecordingEmailSender Emails { get; } = new();
    public HttpClient Client { get; }
    public Guid ClubId { get; private set; }
    public Guid CampaignId { get; private set; }
    public string Manager { get; private set; } = "";
    public string ManagerEmail { get; private set; } = "";

    public static async Task<RecruitmentFlow> StartAsync(ApiFactory factory)
    {
        var flow = new RecruitmentFlow(factory);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTime.UtcNow;
        var club = new Club { Id = Guid.CreateVersion7(), Slug = $"clb-{Guid.NewGuid():N}", Name = "CLB Vòng 2", CreatedAt = now };
        var campaign = new RecruitmentCampaign
        {
            Id = Guid.CreateVersion7(), ClubId = club.Id, Title = "Đợt tuyển vòng 2", Status = CampaignStatus.Published,
            OpenAt = now.AddDays(-1), CloseAt = now.AddDays(30), CreatedAt = now, UpdatedAt = now,
            Rounds =
            [
                new CampaignRound { Id = Guid.CreateVersion7(), RoundType = RoundType.Screening, Order = 1, Name = "Vòng 1" },
                new CampaignRound { Id = Guid.CreateVersion7(), RoundType = RoundType.Interview, Order = 2, Name = "Vòng 2" }
            ]
        };
        db.AddRange(club, campaign);
        await db.SaveChangesAsync();
        flow.ClubId = club.Id;
        flow.CampaignId = campaign.Id;
        (flow.Manager, flow.ManagerEmail, _) = await flow.GrantAsync("MANAGER");
        return flow;
    }

    public static string NewEmail(string prefix = "staff") => $"{prefix}.{Guid.NewGuid():N}@gmail.com";

    /// <summary>Grants a role in this flow's club (MANAGER, RECRUITER, INTERVIEWER) and signs that person in.</summary>
    public async Task<(string Token, string Email, Guid PermissionId)> GrantAsync(string role, string? email = null,
        Guid? clubId = null)
    {
        email ??= NewEmail();
        var club = clubId ?? ClubId;
        var admin = await LoginAsync(ApiFactory.SystemAdminEmail);
        var response = role == "MANAGER"
            ? await SendAsync(admin, HttpMethod.Post, $"/api/admin/clubs/{club}/managers", new { email })
            : await SendAsync(admin, HttpMethod.Post, $"/api/clubs/{club}/staff", new { email, role });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var permissionId = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        return (await LoginAsync(email), email, permissionId);
    }

    public async Task RevokeAsync(Guid permissionId) =>
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(Manager, HttpMethod.Post,
            $"/api/staff-permissions/{permissionId}/revoke")).StatusCode);

    public async Task<string> LoginAsync(string email)
    {
        var response = await Client.PostAsJsonAsync("/api/dev/login", new { email });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString()!;
    }

    /// <summary>Submits an application and returns its id and the applicant's status-link token.</summary>
    public async Task<Applicant> ApplyAsync(string? studentId = null)
    {
        studentId ??= $"SE{Random.Shared.Next(100000, 999999)}";
        var email = NewEmail("ung.vien");
        var response = await Client.PostAsJsonAsync($"/api/public/campaigns/{CampaignId}/applications",
            SubmitApplicationTests.Form(studentId, email));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var mail = Assert.Single(Emails.Sent, m => m.To == email && m.IdempotencyKey == $"application:{id}:received");
        return new Applicant(id, email, StatusLink().Match(mail.HtmlBody).Groups[1].Value);
    }

    /// <summary>Applies, screens PASS and publishes round 1 (booking deadline in 10 days).</summary>
    public async Task<Applicant> InvitedAsync()
    {
        var applicant = await ApplyAsync();
        await ScreenAsync(applicant.Id, "PASS");
        await PublishScreeningAsync();
        return applicant;
    }

    public async Task ScreenAsync(Guid applicationId, string decision) =>
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(Manager, HttpMethod.Put,
            $"/api/applications/{applicationId}/screening-result", new { decision, note = "Ghi chú nội bộ V1" })).StatusCode);

    public async Task PublishScreeningAsync() =>
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(Manager, HttpMethod.Post,
            $"/api/campaigns/{CampaignId}/screening/publish", new { bookingDeadline = DateTime.UtcNow.AddDays(10) })).StatusCode);

    public async Task<Guid> SlotAsync(int capacity = 3, int dayOffset = 3, int hour = 9, int minutes = 60)
    {
        var start = DateTime.UtcNow.Date.AddDays(dayOffset).AddHours(hour);
        var response = await SendAsync(Manager, HttpMethod.Post, $"/api/campaigns/{CampaignId}/slots", new
        {
            startAt = start, endAt = start.AddMinutes(minutes), capacity, mode = "IN_PERSON", location = "Phòng A101"
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    public async Task AssignAsync(Guid slotId, Guid permissionId) =>
        Assert.Equal(HttpStatusCode.Created, (await SendAsync(Manager, HttpMethod.Post,
            $"/api/slots/{slotId}/assignments", new { permissionId })).StatusCode);

    public Task<HttpResponseMessage> BookAsync(Applicant applicant, Guid slotId, string? key = null) =>
        PublicAsync(applicant, HttpMethod.Post, "/api/public/my-application/booking",
            new { slotId, idempotencyKey = key ?? Guid.NewGuid().ToString() });

    public async Task BookedAsync(Applicant applicant, Guid slotId) =>
        Assert.Equal(HttpStatusCode.OK, (await BookAsync(applicant, slotId)).StatusCode);

    public Task<HttpResponseMessage> ChangeAsync(Applicant applicant, Guid newSlotId, string? key = null) =>
        PublicAsync(applicant, HttpMethod.Post, "/api/public/my-application/booking/change",
            new { newSlotId, idempotencyKey = key ?? Guid.NewGuid().ToString() });

    public Task<HttpResponseMessage> PublicAsync(Applicant applicant, HttpMethod method, string url, object? body = null)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Add(MyApplicationController.AccessTokenHeader, applicant.Token);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return Client.SendAsync(request);
    }

    public Task<HttpResponseMessage> SendAsync(string token, HttpMethod method, string url, object? body = null)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return Client.SendAsync(request);
    }

    public async Task<JsonElement> JsonAsync(string token, string url)
    {
        var response = await SendAsync(token, HttpMethod.Get, url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public async Task<JsonElement> MyApplicationAsync(Applicant applicant)
    {
        var response = await PublicAsync(applicant, HttpMethod.Get, "/api/public/my-application");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public async Task ExecuteAsync(FormattableString sql)
    {
        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.ExecuteSqlAsync(sql);
    }

    public async Task<T> QueryAsync<T>(Func<AppDbContext, Task<T>> query)
    {
        using var scope = _factory.Services.CreateScope();
        return await query(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    [GeneratedRegex("/status#t=([A-Za-z0-9_-]+)\"")]
    private static partial Regex StatusLink();
}

public sealed record Applicant(Guid Id, string Email, string Token);
