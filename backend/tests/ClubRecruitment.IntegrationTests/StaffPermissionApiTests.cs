using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ClubRecruitment.Application.DTOs.StaffPermissions;
using ClubRecruitment.Application.Services;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Entities.StaffPermissions;
using ClubRecruitment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ClubRecruitment.IntegrationTests;

/// <summary>T4: SYSTEM_ADMIN grants CLUB_MANAGER; a CLUB_MANAGER grants/revokes RECRUITER and INTERVIEWER in their club.</summary>
public sealed class StaffPermissionApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    public static TheoryData<string, string> Routes => new()
    {
        { "POST", $"/api/admin/clubs/{Guid.NewGuid()}/managers" },
        { "GET", $"/api/clubs/{Guid.NewGuid()}/staff" },
        { "POST", $"/api/clubs/{Guid.NewGuid()}/staff" },
        { "POST", $"/api/staff-permissions/{Guid.NewGuid()}/revoke" }
    };

    [Theory]
    [MemberData(nameof(Routes))]
    public async Task EveryRoute_WithoutToken_IsUnauthorized(string method, string url)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), url);
        if (method == "POST")
        {
            request.Content = JsonContent.Create(new { email = "x@gmail.com", role = "RECRUITER" });
        }

        await FoundationTests.AssertErrorAsync(await _client.SendAsync(request), HttpStatusCode.Unauthorized, "UNAUTHORIZED");
    }

    [Fact]
    public async Task GrantManager_BySystemAdmin_ReturnsTheActivePermission()
    {
        var clubId = await CreateClubAsync();
        var admin = await LoginAsync(ApiFactory.SystemAdminEmail);

        var response = await SendAsync(admin, HttpMethod.Post, $"/api/admin/clubs/{clubId}/managers",
            new { email = "  New.Manager@Gmail.com " });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(clubId, body.GetProperty("clubId").GetGuid());
        Assert.Equal("new.manager@gmail.com", body.GetProperty("email").GetString());
        Assert.Equal("CLUB_MANAGER", body.GetProperty("role").GetString());
        Assert.Equal("ACTIVE", body.GetProperty("status").GetString());
        Assert.Equal(ApiFactory.SystemAdminEmail, body.GetProperty("grantedBy").GetString());
        Assert.EndsWith("Z", body.GetProperty("grantedAt").GetString());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("revokedAt").ValueKind);
    }

    [Fact]
    public async Task GrantManager_ByAnyoneElse_IsForbidden_EvenAnotherClubsManager()
    {
        var clubId = await CreateClubAsync();
        var manager = await ManagerOfAsync(await CreateClubAsync());

        var response = await SendAsync(manager, HttpMethod.Post, $"/api/admin/clubs/{clubId}/managers",
            new { email = NewEmail() });

        await FoundationTests.AssertErrorAsync(response, HttpStatusCode.Forbidden, "SYSTEM_ADMIN_REQUIRED");
    }

    [Fact]
    public async Task GrantManager_UnknownClub_IsNotFound()
    {
        var response = await SendAsync(await LoginAsync(ApiFactory.SystemAdminEmail), HttpMethod.Post,
            $"/api/admin/clubs/{Guid.NewGuid()}/managers", new { email = NewEmail() });

        await FoundationTests.AssertErrorAsync(response, HttpStatusCode.NotFound, "CLUB_NOT_FOUND");
    }

    public static TheoryData<string?> InvalidEmails => new()
    {
        null,
        "",
        "   ",
        "khong-phai-email",
        "@gmail.com",
        "name@",
        "two@@gmail.com",
        "in side@gmail.com",
        "tab\t@gmail.com",
        "nguyễn@gmail.com",
        (char)0x212A + "ate@gmail.com", // Kelvin sign: lowercases to an ASCII 'k', so it is checked before lowercasing.
        new string('a', 311) + "@gmail.com" // 321 characters, one over the column limit.
    };

    [Theory]
    [MemberData(nameof(InvalidEmails))]
    public async Task Grant_InvalidEmail_IsAValidationError(string? email)
    {
        var clubId = await CreateClubAsync();
        var admin = await LoginAsync(ApiFactory.SystemAdminEmail);

        var manager = await SendAsync(admin, HttpMethod.Post, $"/api/admin/clubs/{clubId}/managers", new { email });
        var staff = await SendAsync(admin, HttpMethod.Post, $"/api/clubs/{clubId}/staff", new { email, role = "RECRUITER" });

        await FoundationTests.AssertErrorAsync(manager, HttpStatusCode.BadRequest, "VALIDATION_ERROR");
        await FoundationTests.AssertErrorAsync(staff, HttpStatusCode.BadRequest, "VALIDATION_ERROR");
        Assert.Equal(0, await CountGrantsAsync(clubId));
    }

    [Fact]
    public async Task Grant_SameActiveRoleTwice_IsAConflict_AfterRevokeItCanBeGrantedAgain()
    {
        var clubId = await CreateClubAsync();
        var admin = await LoginAsync(ApiFactory.SystemAdminEmail);
        var email = NewEmail();

        var first = await GrantAsync(admin, clubId, email, "RECRUITER");
        var again = await SendAsync(admin, HttpMethod.Post, $"/api/clubs/{clubId}/staff",
            new { email = email.ToUpperInvariant(), role = "RECRUITER" });
        await FoundationTests.AssertErrorAsync(again, HttpStatusCode.Conflict, "PERMISSION_ALREADY_GRANTED");

        Assert.Equal(HttpStatusCode.NoContent, (await RevokeAsync(admin, first)).StatusCode);
        var regranted = await GrantAsync(admin, clubId, email, "RECRUITER");

        Assert.NotEqual(first, regranted);
    }

    [Fact]
    public async Task Grant_ParallelDuplicates_OneCreatedTheRestConflict()
    {
        var clubId = await CreateClubAsync();
        var admin = await LoginAsync(ApiFactory.SystemAdminEmail);
        var email = NewEmail();

        var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ =>
            SendAsync(admin, HttpMethod.Post, $"/api/admin/clubs/{clubId}/managers", new { email })));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        foreach (var response in responses.Where(r => r.StatusCode != HttpStatusCode.Created))
        {
            await FoundationTests.AssertErrorAsync(response, HttpStatusCode.Conflict, "PERMISSION_ALREADY_GRANTED");
        }

        Assert.Equal(1, await CountGrantsAsync(clubId));
    }

    [Fact]
    public async Task Manager_GrantsRecruiterAndInterviewer_InOwnClubOnly()
    {
        var clubId = await CreateClubAsync();
        var otherClubId = await CreateClubAsync();
        var manager = await ManagerOfAsync(clubId);

        await GrantAsync(manager, clubId, NewEmail(), "RECRUITER");
        await GrantAsync(manager, clubId, NewEmail(), "INTERVIEWER");
        var elsewhere = await SendAsync(manager, HttpMethod.Post, $"/api/clubs/{otherClubId}/staff",
            new { email = NewEmail(), role = "RECRUITER" });

        await FoundationTests.AssertErrorAsync(elsewhere, HttpStatusCode.Forbidden, "CLUB_PERMISSION_REQUIRED");
    }

    [Theory]
    [InlineData("CLUB_MANAGER")]
    [InlineData("SYSTEM_ADMIN")]
    [InlineData("recruiter ")]
    [InlineData("")]
    [InlineData(null)]
    public async Task GrantStaff_RoleOtherThanRecruiterOrInterviewer_IsAValidationError(string? role)
    {
        var clubId = await CreateClubAsync();
        var manager = await ManagerOfAsync(clubId);

        var response = await SendAsync(manager, HttpMethod.Post, $"/api/clubs/{clubId}/staff", new { email = NewEmail(), role });

        await FoundationTests.AssertErrorAsync(response, HttpStatusCode.BadRequest, "VALIDATION_ERROR");
        Assert.Equal(1, await CountGrantsAsync(clubId));
    }

    [Theory]
    [InlineData("RECRUITER")]
    [InlineData("INTERVIEWER")]
    public async Task RecruiterOrInterviewer_CannotGrantListOrRevoke(string role)
    {
        var clubId = await CreateClubAsync();
        var admin = await LoginAsync(ApiFactory.SystemAdminEmail);
        var email = NewEmail();
        await GrantAsync(admin, clubId, email, role);
        var colleague = await GrantAsync(admin, clubId, NewEmail(), "INTERVIEWER");
        var staff = await LoginAsync(email);

        var grant = await SendAsync(staff, HttpMethod.Post, $"/api/clubs/{clubId}/staff", new { email = NewEmail(), role = "RECRUITER" });
        var list = await SendAsync(staff, HttpMethod.Get, $"/api/clubs/{clubId}/staff");
        var revoke = await RevokeAsync(staff, colleague);

        await FoundationTests.AssertErrorAsync(grant, HttpStatusCode.Forbidden, "CLUB_PERMISSION_REQUIRED");
        await FoundationTests.AssertErrorAsync(list, HttpStatusCode.Forbidden, "CLUB_PERMISSION_REQUIRED");
        await FoundationTests.AssertErrorAsync(revoke, HttpStatusCode.Forbidden, "CLUB_PERMISSION_REQUIRED");
    }

    [Fact]
    public async Task ListStaff_ShowsTheClubsHistory_FilteredByStatus()
    {
        var clubId = await CreateClubAsync();
        var otherClubId = await CreateClubAsync();
        var manager = await ManagerOfAsync(clubId);
        var recruiter = await GrantAsync(manager, clubId, NewEmail(), "RECRUITER");
        await GrantAsync(manager, clubId, NewEmail(), "INTERVIEWER");
        await RevokeAsync(manager, recruiter);
        await ManagerOfAsync(otherClubId);

        var all = await ListAsync(manager, clubId);
        var active = await ListAsync(manager, clubId, "?status=ACTIVE");
        var revoked = await ListAsync(manager, clubId, "?status=REVOKED");
        var adminView = await ListAsync(await LoginAsync(ApiFactory.SystemAdminEmail), clubId);
        var otherClub = await SendAsync(manager, HttpMethod.Get, $"/api/clubs/{otherClubId}/staff");

        Assert.Equal(3, all.Length);
        Assert.All(all, p => Assert.Equal(clubId, p.GetProperty("clubId").GetGuid()));
        Assert.Equal(["CLUB_MANAGER", "INTERVIEWER"], active.Select(p => p.GetProperty("role").GetString()).Order());
        var revokedRow = Assert.Single(revoked);
        Assert.Equal(recruiter, revokedRow.GetProperty("id").GetGuid());
        Assert.Equal("REVOKED", revokedRow.GetProperty("status").GetString());
        Assert.NotEqual(JsonValueKind.Null, revokedRow.GetProperty("revokedAt").ValueKind);
        Assert.Equal(3, adminView.Length);
        await FoundationTests.AssertErrorAsync(otherClub, HttpStatusCode.Forbidden, "CLUB_PERMISSION_REQUIRED");
    }

    [Fact]
    public async Task ListStaff_UnknownClub_IsNotFoundForAdmin_ForbiddenForOthers()
    {
        var unknown = Guid.NewGuid();

        var asAdmin = await SendAsync(await LoginAsync(ApiFactory.SystemAdminEmail), HttpMethod.Get, $"/api/clubs/{unknown}/staff");
        var asManager = await SendAsync(await ManagerOfAsync(await CreateClubAsync()), HttpMethod.Get, $"/api/clubs/{unknown}/staff");

        await FoundationTests.AssertErrorAsync(asAdmin, HttpStatusCode.NotFound, "CLUB_NOT_FOUND");
        await FoundationTests.AssertErrorAsync(asManager, HttpStatusCode.Forbidden, "CLUB_PERMISSION_REQUIRED");
    }

    [Fact]
    public async Task Revoke_ByManager_RecordsWhoAndWhen_AndIsIdempotent()
    {
        var clubId = await CreateClubAsync();
        var managerEmail = NewEmail();
        var manager = await ManagerOfAsync(clubId, managerEmail);
        var interviewer = await GrantAsync(manager, clubId, NewEmail(), "INTERVIEWER");

        var first = await RevokeAsync(manager, interviewer);
        var second = await RevokeAsync(manager, interviewer);

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, second.StatusCode);
        var row = await FindAsync(interviewer);
        Assert.Equal(PermissionStatus.Revoked, row.Status);
        Assert.Equal(managerEmail, row.RevokedBy);
        Assert.NotNull(row.RevokedAt);
    }

    [Fact]
    public async Task Revoke_ManagerPermission_NeedsSystemAdmin()
    {
        var clubId = await CreateClubAsync();
        var admin = await LoginAsync(ApiFactory.SystemAdminEmail);
        var manager = await ManagerOfAsync(clubId);
        var coManager = await GrantManagerAsync(admin, clubId, NewEmail());

        var byManager = await RevokeAsync(manager, coManager);
        await FoundationTests.AssertErrorAsync(byManager, HttpStatusCode.Forbidden, "SYSTEM_ADMIN_REQUIRED");
        Assert.Equal(PermissionStatus.Active, (await FindAsync(coManager)).Status);

        Assert.Equal(HttpStatusCode.NoContent, (await RevokeAsync(admin, coManager)).StatusCode);
        Assert.Equal(PermissionStatus.Revoked, (await FindAsync(coManager)).Status);
    }

    [Fact]
    public async Task Revoke_OtherClubsPermission_IsForbidden_UnknownIsNotFound()
    {
        var admin = await LoginAsync(ApiFactory.SystemAdminEmail);
        var otherClubId = await CreateClubAsync();
        var foreign = await GrantAsync(admin, otherClubId, NewEmail(), "RECRUITER");
        var manager = await ManagerOfAsync(await CreateClubAsync());

        var forbidden = await RevokeAsync(manager, foreign);
        var unknown = await RevokeAsync(manager, Guid.NewGuid());

        await FoundationTests.AssertErrorAsync(forbidden, HttpStatusCode.Forbidden, "CLUB_PERMISSION_REQUIRED");
        await FoundationTests.AssertErrorAsync(unknown, HttpStatusCode.NotFound, "PERMISSION_NOT_FOUND");
        Assert.Equal(PermissionStatus.Active, (await FindAsync(foreign)).Status);
    }

    [Fact]
    public async Task RevokedManager_IsBlockedOnTheNextRequest_WithTheSameToken()
    {
        var clubId = await CreateClubAsync();
        var admin = await LoginAsync(ApiFactory.SystemAdminEmail);
        var email = NewEmail();
        var permissionId = await GrantManagerAsync(admin, clubId, email);
        var manager = await LoginAsync(email);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(manager, HttpMethod.Get, $"/api/clubs/{clubId}/staff")).StatusCode);

        await RevokeAsync(admin, permissionId);

        var list = await SendAsync(manager, HttpMethod.Get, $"/api/clubs/{clubId}/staff");
        var grant = await SendAsync(manager, HttpMethod.Post, $"/api/clubs/{clubId}/staff", new { email = NewEmail(), role = "RECRUITER" });
        await FoundationTests.AssertErrorAsync(list, HttpStatusCode.Forbidden, "PERMISSION_REVOKED");
        await FoundationTests.AssertErrorAsync(grant, HttpStatusCode.Forbidden, "PERMISSION_REVOKED");
    }

    [Fact]
    public async Task Me_ListsActiveRolesPerClub_AndDropsThemAfterRevoke()
    {
        var clubId = await CreateClubAsync("A CLB T4");
        var otherClubId = await CreateClubAsync("B CLB T4");
        var admin = await LoginAsync(ApiFactory.SystemAdminEmail);
        var email = NewEmail();
        await GrantManagerAsync(admin, clubId, email);
        await GrantAsync(admin, clubId, email, "INTERVIEWER");
        var recruiter = await GrantAsync(admin, otherClubId, email, "RECRUITER");
        var token = await LoginAsync(email);

        var clubs = (await MeAsync(token)).GetProperty("clubs");
        Assert.Equal(2, clubs.GetArrayLength());
        Assert.Equal(clubId, clubs[0].GetProperty("clubId").GetGuid());
        Assert.Equal("A CLB T4", clubs[0].GetProperty("name").GetString());
        Assert.Equal(["CLUB_MANAGER", "INTERVIEWER"], clubs[0].GetProperty("roles").EnumerateArray().Select(r => r.GetString()));
        Assert.Equal(["RECRUITER"], clubs[1].GetProperty("roles").EnumerateArray().Select(r => r.GetString()));

        await RevokeAsync(admin, recruiter);

        var after = (await MeAsync(token)).GetProperty("clubs");
        Assert.Equal(clubId, Assert.Single(after.EnumerateArray()).GetProperty("clubId").GetGuid());
    }

    [Fact]
    public async Task RevokedStaff_UsingTheirOldToken_GetPermissionRevoked_OnTheNextRequest()
    {
        var clubId = await CreateClubAsync();
        var manager = await ManagerOfAsync(clubId);
        var recruiterEmail = NewEmail();
        var recruiterPermission = await GrantAsync(manager, clubId, recruiterEmail, "RECRUITER");
        var recruiter = await LoginAsync(recruiterEmail);
        Assert.Equal(HttpStatusCode.OK,
            (await SendAsync(recruiter, HttpMethod.Get, $"/api/clubs/{clubId}/campaigns")).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await RevokeAsync(manager, recruiterPermission)).StatusCode);
        var afterRevoke = await SendAsync(recruiter, HttpMethod.Get, $"/api/clubs/{clubId}/campaigns");
        var neverGranted = await SendAsync(await LoginAsync(NewEmail()), HttpMethod.Get, $"/api/clubs/{clubId}/campaigns");

        await FoundationTests.AssertErrorAsync(afterRevoke, HttpStatusCode.Forbidden, "PERMISSION_REVOKED");
        await FoundationTests.AssertErrorAsync(neverGranted, HttpStatusCode.Forbidden, "CLUB_PERMISSION_REQUIRED");
    }

    private static string NewEmail() => $"staff.{Guid.NewGuid():N}@gmail.com";

    private async Task<Guid> CreateClubAsync(string? name = null)
    {
        var id = Guid.CreateVersion7();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Clubs.Add(new Club { Id = id, Slug = $"clb-{id:N}", Name = name ?? $"CLB {id:N}", CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        return id;
    }

    private async Task<string> ManagerOfAsync(Guid clubId, string? email = null)
    {
        email ??= NewEmail();
        await GrantManagerAsync(await LoginAsync(ApiFactory.SystemAdminEmail), clubId, email);
        return await LoginAsync(email);
    }

    private async Task<Guid> GrantManagerAsync(string token, Guid clubId, string email)
    {
        var response = await SendAsync(token, HttpMethod.Post, $"/api/admin/clubs/{clubId}/managers", new { email });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private async Task<Guid> GrantAsync(string token, Guid clubId, string email, string role)
    {
        var response = await SendAsync(token, HttpMethod.Post, $"/api/clubs/{clubId}/staff", new { email, role });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(role, body.GetProperty("role").GetString());
        return body.GetProperty("id").GetGuid();
    }

    private Task<HttpResponseMessage> RevokeAsync(string token, Guid permissionId) =>
        SendAsync(token, HttpMethod.Post, $"/api/staff-permissions/{permissionId}/revoke");

    private async Task<JsonElement[]> ListAsync(string token, Guid clubId, string query = "")
    {
        var response = await SendAsync(token, HttpMethod.Get, $"/api/clubs/{clubId}/staff{query}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement[]>())!;
    }

    private async Task<JsonElement> MeAsync(string token)
    {
        var response = await SendAsync(token, HttpMethod.Get, "/api/me");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private async Task<ClubUserPermission> FindAsync(Guid permissionId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.ClubUserPermissions.AsNoTracking().SingleAsync(p => p.Id == permissionId);
    }

    private async Task<int> CountGrantsAsync(Guid clubId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.ClubUserPermissions.CountAsync(p => p.ClubId == clubId);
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
