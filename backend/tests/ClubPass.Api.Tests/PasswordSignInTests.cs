using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ClubPass.Api.Features.Auth;
using ClubPass.Api.Features.Staff;
using ClubPass.Api.Features.StaffPermissions;
using ClubPass.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ClubPass.Api.Tests;

/// <summary>
/// Host with the five prepared staff accounts and no demo campaign. Development only so that startup migrates the
/// throwaway database before seeding (production never migrates on startup).
/// </summary>
public class StaffSeedApiFactory : ApiFactory
{
    public const string Password = "demo-pass-2026";
    public const string AdminPassword = "admin-only-pass-2026";

    protected override bool SeedDemoData => false;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting(StaffAccountSeeder.EnabledKey, "true");
        builder.UseSetting(StaffAccountSeeder.PasswordKey, Password);
        builder.UseSetting(StaffAccountSeeder.AccountPasswordPrefix + "admin", AdminPassword);
    }
}

public sealed class PasswordSignInTests(StaffSeedApiFactory factory) : IClassFixture<StaffSeedApiFactory>
{
    private const string Url = "/api/auth/login";

    private Task<HttpResponseMessage> LoginAsync(string username, string password) =>
        factory.CreateClient().PostAsJsonAsync(Url, new { username, password });

    [Fact]
    public async Task Admin_SignsIn_IsSystemAdmin_WithoutBeingListedInConfiguration()
    {
        var response = await LoginAsync(" Admin ", StaffSeedApiFactory.AdminPassword);

        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var me = body.GetProperty("me");
        Assert.True(me.GetProperty("isSystemAdmin").GetBoolean());
        Assert.Equal(StaffAccountSeeder.AdminEmail, me.GetProperty("email").GetString());

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body.GetProperty("accessToken").GetString());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/me")).StatusCode);
    }

    [Fact]
    public async Task Admin_HasItsOwnPassword_TheSharedOneDoesNotWork()
    {
        await FoundationTests.AssertErrorAsync(await LoginAsync("admin", StaffSeedApiFactory.Password),
            HttpStatusCode.Unauthorized, AuthService.InvalidCredentials);
    }

    [Theory]
    [InlineData("quanly", "CLUB_MANAGER")]
    [InlineData("bantuyen", "RECRUITER")]
    [InlineData("phongvan1", "INTERVIEWER")]
    public async Task ClubStaff_SignIn_WithTheirRoleInTheDemoClub(string username, string role)
    {
        var response = await LoginAsync(username, StaffSeedApiFactory.Password);

        response.EnsureSuccessStatusCode();
        var me = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("me");
        Assert.False(me.GetProperty("isSystemAdmin").GetBoolean());
        var club = Assert.Single(me.GetProperty("clubs").EnumerateArray());
        Assert.Equal(DemoDataSeeder.MediaClubId, club.GetProperty("clubId").GetGuid());
        Assert.Equal([role], club.GetProperty("roles").EnumerateArray().Select(r => r.GetString()));
    }

    [Fact]
    public async Task WrongPassword_AndUnknownUser_GetTheSameAnswer()
    {
        await FoundationTests.AssertErrorAsync(await LoginAsync("phongvan1", "wrong-password"),
            HttpStatusCode.Unauthorized, AuthService.InvalidCredentials);
        await FoundationTests.AssertErrorAsync(await LoginAsync("nobody", StaffSeedApiFactory.Password),
            HttpStatusCode.Unauthorized, AuthService.InvalidCredentials);
    }

    [Fact]
    public async Task MissingFields_AreValidationErrors()
    {
        var response = await factory.CreateClient().PostAsJsonAsync(Url, new { username = "", password = "" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task FiveWrongPasswords_LockTheAccount_EvenForTheRightPassword()
    {
        for (var i = 0; i < 4; i++)
        {
            await FoundationTests.AssertErrorAsync(await LoginAsync("phongvan2", "wrong-password"),
                HttpStatusCode.Unauthorized, AuthService.InvalidCredentials);
        }

        await FoundationTests.AssertErrorAsync(await LoginAsync("phongvan2", "wrong-password"),
            (HttpStatusCode)StatusCodes.Status423Locked, AuthService.AccountLocked);
        await FoundationTests.AssertErrorAsync(await LoginAsync("phongvan2", StaffSeedApiFactory.Password),
            (HttpStatusCode)StatusCodes.Status423Locked, AuthService.AccountLocked);
    }

    [Fact]
    public async Task RevokedAccount_CannotSignIn_AndRestartDoesNotGrantItAgain()
    {
        await LoginAsync("bantuyen", StaffSeedApiFactory.Password); // account exists and works first
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.ClubUserPermissions.Where(p => p.Email == "bantuyen@clubpass.local")
                .ExecuteUpdateAsync(s => s
                    .SetProperty(p => p.Status, PermissionStatus.Revoked)
                    .SetProperty(p => p.RevokedAt, DateTime.UtcNow)
                    .SetProperty(p => p.RevokedBy, "quanly@clubpass.local"));

            await StaffAccountSeeder.SeedAsync(scope.ServiceProvider); // what a restart does
        }

        await FoundationTests.AssertErrorAsync(await LoginAsync("bantuyen", StaffSeedApiFactory.Password),
            HttpStatusCode.Forbidden, AuthService.PermissionRevoked);

        using var check = factory.Services.CreateScope();
        Assert.Equal(1, await check.ServiceProvider.GetRequiredService<AppDbContext>().ClubUserPermissions
            .CountAsync(p => p.Email == "bantuyen@clubpass.local"));
    }

    [Fact]
    public async Task SeedingTwice_KeepsFiveAccounts()
    {
        using var scope = factory.Services.CreateScope();
        await StaffAccountSeeder.SeedAsync(scope.ServiceProvider);

        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var names = await db.Users.Select(u => u.UserName).ToListAsync();
        foreach (var account in StaffAccountSeeder.Accounts)
        {
            Assert.Single(names, account.UserName);
        }
    }
}

/// <summary>A new Seed:StaffPassword applied on restart replaces the old password.</summary>
public sealed class StaffPasswordRotationTests(StaffSeedApiFactory factory) : IClassFixture<StaffSeedApiFactory>
{
    [Fact]
    public async Task Restart_WithNewPassword_ChangesIt()
    {
        var restarted = factory.WithWebHostBuilder(builder => builder.UseSetting(StaffAccountSeeder.PasswordKey, "rotated-pass-2027"));
        var client = restarted.CreateClient();

        await FoundationTests.AssertErrorAsync(
            await client.PostAsJsonAsync("/api/auth/login", new { username = "quanly", password = StaffSeedApiFactory.Password }),
            HttpStatusCode.Unauthorized, AuthService.InvalidCredentials);
        (await client.PostAsJsonAsync("/api/auth/login", new { username = "quanly", password = "rotated-pass-2027" }))
            .EnsureSuccessStatusCode();
    }
}
