using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.Services;
using ClubRecruitment.Domain.Entities.Staff;
using ClubRecruitment.Domain.Entities.StaffPermissions;
using ClubRecruitment.Infrastructure.Google;
using ClubRecruitment.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ClubRecruitment.IntegrationTests;

public sealed class GoogleSignInTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Url = "/api/auth/google";

    /// <summary>Stands in for Google: token "ok:&lt;subject&gt;:&lt;email&gt;" is valid, "unverified:..." has an unverified email.</summary>
    private sealed class FakeGoogle : IGoogleTokenVerifier
    {
        public Task<GoogleIdentity?> VerifyAsync(string idToken)
        {
            var parts = idToken.Split(':');
            return Task.FromResult(parts is [var kind, var subject, var email] && kind is "ok" or "unverified"
                ? new GoogleIdentity(subject, email, kind == "ok", "Google Name")
                : null);
        }
    }

    private HttpClient Client(string? clientId = "test-client.apps.googleusercontent.com") =>
        factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Google:ClientId", clientId ?? "");
            builder.ConfigureTestServices(services => services.AddSingleton<IGoogleTokenVerifier, FakeGoogle>());
        }).CreateClient();

    [Fact]
    public async Task SystemAdmin_SignsIn_GetsJwtThatWorksOnMe()
    {
        var client = Client();

        var response = await client.PostAsJsonAsync(Url, new { idToken = $"ok:sub-admin:{ApiFactory.SystemAdminEmail.ToUpperInvariant()}" });

        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(body.GetProperty("me").GetProperty("isSystemAdmin").GetBoolean());
        Assert.Equal(ApiFactory.SystemAdminEmail, body.GetProperty("me").GetProperty("email").GetString());

        var me = new HttpRequestMessage(HttpMethod.Get, "/api/me");
        me.Headers.Authorization = new AuthenticationHeaderValue("Bearer", body.GetProperty("accessToken").GetString());
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(me)).StatusCode);

        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<StaffUser>>();
        var linked = await users.FindByLoginAsync(StaffAccountService.GoogleProvider, "sub-admin");
        Assert.Equal(ApiFactory.SystemAdminEmail, linked?.Email);
    }

    [Fact]
    public async Task GmailWithoutRights_IsRefused_AndGetsNoAccount()
    {
        var response = await Client().PostAsJsonAsync(Url, new { idToken = "ok:sub-x:stranger@gmail.com" });

        await FoundationTests.AssertErrorAsync(response, HttpStatusCode.Forbidden, AuthService.AccessNotGranted);
        using var scope = factory.Services.CreateScope();
        Assert.False(await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users
            .AnyAsync(u => u.NormalizedEmail == "STRANGER@GMAIL.COM"));
    }

    [Fact]
    public async Task InvalidToken_IsRejected()
    {
        var response = await Client().PostAsJsonAsync(Url, new { idToken = "forged" });

        await FoundationTests.AssertErrorAsync(response, HttpStatusCode.Unauthorized, AuthService.GoogleTokenInvalid);
    }

    [Fact]
    public async Task UnverifiedGoogleEmail_IsRejected()
    {
        var response = await Client().PostAsJsonAsync(Url, new { idToken = $"unverified:sub-u:{ApiFactory.SystemAdminEmail}" });

        await FoundationTests.AssertErrorAsync(response, HttpStatusCode.Unauthorized, AuthService.GoogleEmailNotVerified);
    }

    [Fact]
    public async Task AnotherGoogleAccount_ForAnAlreadyLinkedEmail_IsRejected()
    {
        var client = Client();
        (await client.PostAsJsonAsync(Url, new { idToken = "ok:sub-first:other@clubpass.test" })).EnsureSuccessStatusCode();

        var response = await client.PostAsJsonAsync(Url, new { idToken = "ok:sub-second:other@clubpass.test" });

        await FoundationTests.AssertErrorAsync(response, HttpStatusCode.Forbidden, StaffAccountService.GoogleAccountMismatch);
    }

    [Fact]
    public async Task SameGoogleAccount_SignsInAgain_WithOneLinkedLogin()
    {
        var client = Client();
        var token = new { idToken = "ok:sub-again:google-admin@clubpass.test" };

        (await client.PostAsJsonAsync(Url, token)).EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync(Url, token)).EnsureSuccessStatusCode();

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await db.UserLogins.CountAsync(l => l.ProviderKey == "sub-again"));
    }

    [Fact]
    public async Task GoogleNotConfigured_ReturnsServiceUnavailable()
    {
        var response = await Client(clientId: null).PostAsJsonAsync(Url, new { idToken = "ok:s:a@b.c" });

        await FoundationTests.AssertErrorAsync(response, HttpStatusCode.ServiceUnavailable, AuthService.GoogleNotConfigured);
    }

    [Fact]
    public async Task MissingIdToken_ReturnsValidationError()
    {
        var response = await Client().PostAsJsonAsync(Url, new { });

        await FoundationTests.AssertErrorAsync(response, HttpStatusCode.BadRequest, "VALIDATION_ERROR");
    }

    [Fact]
    public async Task ClubStaffWithActivePermission_SignsIn_AndMeListsTheClub()
    {
        await GrantAsync("recruiter.t5@gmail.com", StaffRole.Recruiter);

        var response = await Client().PostAsJsonAsync(Url, new { idToken = "ok:sub-recruiter:Recruiter.T5@Gmail.com" });

        response.EnsureSuccessStatusCode();
        var me = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("me");
        Assert.False(me.GetProperty("isSystemAdmin").GetBoolean());
        var club = Assert.Single(me.GetProperty("clubs").EnumerateArray());
        Assert.Equal(DemoDataSeeder.MediaClubId, club.GetProperty("clubId").GetGuid());
        Assert.Equal(["RECRUITER"], club.GetProperty("roles").EnumerateArray().Select(role => role.GetString()));
    }

    [Fact]
    public async Task RevokedPermission_IsRefusedAtTheNextSignIn()
    {
        var permissionId = await GrantAsync("interviewer.t5@gmail.com", StaffRole.Interviewer);
        var client = Client();
        const string idToken = "ok:sub-interviewer:interviewer.t5@gmail.com";
        (await client.PostAsJsonAsync(Url, new { idToken })).EnsureSuccessStatusCode();

        using (var scope = factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().ClubUserPermissions
                .Where(permission => permission.Id == permissionId)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(permission => permission.Status, PermissionStatus.Revoked)
                    .SetProperty(permission => permission.RevokedBy, ApiFactory.SystemAdminEmail)
                    .SetProperty(permission => permission.RevokedAt, DateTime.UtcNow));
        }

        var again = await client.PostAsJsonAsync(Url, new { idToken });

        await FoundationTests.AssertErrorAsync(again, HttpStatusCode.Forbidden, AuthService.PermissionRevoked);
    }

    private async Task<Guid> GrantAsync(string email, StaffRole role)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var permission = new ClubUserPermission
        {
            Id = Guid.CreateVersion7(),
            ClubId = DemoDataSeeder.MediaClubId,
            Email = email,
            Role = role,
            GrantedBy = ApiFactory.SystemAdminEmail,
            GrantedAt = DateTime.UtcNow
        };
        db.ClubUserPermissions.Add(permission);
        await db.SaveChangesAsync();
        return permission.Id;
    }
}

public sealed class GoogleTokenVerifierTests
{
    [Theory]
    [InlineData("not-a-jwt")]
    [InlineData("eyJhbGciOiJSUzI1NiJ9.eyJzdWIiOiIxIn0.c2ln")]
    public async Task RealVerifier_RejectsMalformedOrUnsignedTokens(string idToken)
    {
        var configuration = new Microsoft.Extensions.Configuration.ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Google:ClientId"] = "test-client" })
            .Build();
        var verifier = new GoogleTokenVerifier(configuration,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<GoogleTokenVerifier>.Instance);

        Assert.Null(await verifier.VerifyAsync(idToken));
    }
}
