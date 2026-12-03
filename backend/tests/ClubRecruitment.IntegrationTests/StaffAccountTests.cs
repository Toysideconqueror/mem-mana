using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ClubRecruitment.Application.Services;
using ClubRecruitment.Domain.Entities.Staff;
using ClubRecruitment.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ClubRecruitment.IntegrationTests;

public sealed class StaffAccountTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Me_WithoutToken_ReturnsStandardUnauthorized()
    {
        var response = await _client.GetAsync("/api/me");

        await FoundationTests.AssertErrorAsync(response, HttpStatusCode.Unauthorized, "UNAUTHORIZED");
    }

    [Fact]
    public async Task Me_WithInvalidToken_ReturnsStandardUnauthorized()
    {
        var response = await SendMeAsync("not-a-jwt");

        await FoundationTests.AssertErrorAsync(response, HttpStatusCode.Unauthorized, "UNAUTHORIZED");
    }

    [Fact]
    public async Task Me_ReturnsTheSignedInStaffMember_WithoutClubRights()
    {
        var token = await LoginAsync("Recruiter.One@Gmail.com", "Nguyễn Văn A");

        var response = await SendMeAsync(token);

        response.EnsureSuccessStatusCode();
        var me = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("recruiter.one@gmail.com", me.GetProperty("email").GetString());
        Assert.Equal("Nguyễn Văn A", me.GetProperty("name").GetString());
        Assert.False(me.GetProperty("isSystemAdmin").GetBoolean());
        Assert.Equal(0, me.GetProperty("clubs").GetArrayLength());
    }

    [Fact]
    public async Task Me_SystemAdminComesFromConfiguration()
    {
        var me = await (await SendMeAsync(await LoginAsync(ApiFactory.SystemAdminEmail)))
            .Content.ReadFromJsonAsync<JsonElement>();

        Assert.True(me.GetProperty("isSystemAdmin").GetBoolean());
    }

    [Fact]
    public async Task SignIn_SameGmailTwice_ReusesOneAccountWithoutPassword()
    {
        await LoginAsync("same.person@gmail.com", "Old Name");
        await LoginAsync("  SAME.person@gmail.com ", "New Name");

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.Users.SingleAsync(u => u.NormalizedEmail == "SAME.PERSON@GMAIL.COM");
        Assert.Equal("same.person@gmail.com", user.Email);
        Assert.Equal("New Name", user.DisplayName);
        Assert.Null(user.PasswordHash);
        Assert.NotNull(user.LastLoginAt);
    }

    [Fact]
    public async Task SignIn_ParallelFirstLogins_AllSucceedWithOneAccount()
    {
        var responses = await Task.WhenAll(Enumerable.Range(0, 8)
            .Select(_ => _client.PostAsJsonAsync("/api/dev/login", new { email = "parallel@gmail.com" })));

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await db.Users.CountAsync(u => u.NormalizedEmail == "PARALLEL@GMAIL.COM"));
    }

    [Fact]
    public async Task Me_AfterAccountDeleted_RejectsTheStillValidToken()
    {
        var token = await LoginAsync("leaving@gmail.com");
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<StaffUser>>();
            await users.DeleteAsync((await users.FindByEmailAsync("leaving@gmail.com"))!);
        }

        var response = await SendMeAsync(token);

        await FoundationTests.AssertErrorAsync(response, HttpStatusCode.Unauthorized, StaffAccountService.AccountNotFound);
    }

    private async Task<string> LoginAsync(string email, string? name = null)
    {
        var response = await _client.PostAsJsonAsync("/api/dev/login", new { email, name });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString()!;
    }

    private Task<HttpResponseMessage> SendMeAsync(string token)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/me");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return _client.SendAsync(request);
    }
}
