using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ClubRecruitment.API.Controllers;
using ClubRecruitment.Application.Services;
using ClubRecruitment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ClubRecruitment.IntegrationTests;

public sealed partial class MyApplicationTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Url = "/api/public/my-application";

    [Fact]
    public async Task StatusLink_FromConfirmationEmail_ShowsOnlyTheApplicantsOwnSubmission()
    {
        var (client, token, applicationId) = await SubmitAsync("SE200001");

        var response = await GetAsync(client, token);

        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(applicationId, body.GetProperty("applicationId").GetGuid());
        Assert.Equal("SE200001", body.GetProperty("studentId").GetString());
        Assert.Equal("CLB Truyền thông", body.GetProperty("clubName").GetString());
        Assert.Equal("SUBMITTED", body.GetProperty("status").GetString());
        Assert.Equal(
            ["applicationId", "booking", "bookingDeadline", "campaignId", "campaignTitle", "clubName", "fullName", "status", "studentId", "submittedAt"],
            body.EnumerateObject().Select(p => p.Name).Order());
    }

    [Fact]
    public async Task Token_IsStoredOnlyAsSha256Hash()
    {
        var (_, token, applicationId) = await SubmitAsync("SE200002");

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var stored = await db.ApplicationAccessTokens.SingleAsync(t => t.ApplicationId == applicationId);
        Assert.Equal(SHA256.HashData(Encoding.UTF8.GetBytes(token)), stored.TokenHash);
        Assert.Equal(43, token.Length); // 32 random bytes, base64url
        Assert.True(stored.ExpiresAt > DateTime.UtcNow.AddDays(170));
    }

    [Fact]
    public async Task MissingOrWrongToken_IsRejected()
    {
        var (client, _, applicationId) = await SubmitAsync("SE200003");

        await FoundationTests.AssertErrorAsync(await client.GetAsync(Url), HttpStatusCode.Unauthorized, ApplicationService.AccessTokenInvalid);
        foreach (var guess in new[] { "wrong-token", applicationId.ToString(), "SE200003" })
        {
            await FoundationTests.AssertErrorAsync(await GetAsync(client, guess), HttpStatusCode.Unauthorized,
                ApplicationService.AccessTokenInvalid);
        }
    }

    [Fact]
    public async Task TokenInQueryString_IsNotAccepted()
    {
        var (client, token, _) = await SubmitAsync("SE200004");

        var response = await client.GetAsync($"{Url}?t={token}&accessToken={token}");

        await FoundationTests.AssertErrorAsync(response, HttpStatusCode.Unauthorized, ApplicationService.AccessTokenInvalid);
    }

    [Fact]
    public async Task ExpiredToken_IsRejected()
    {
        var (client, token, applicationId) = await SubmitAsync("SE200005");
        using (var scope = factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().ApplicationAccessTokens
                .Where(t => t.ApplicationId == applicationId)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.ExpiresAt, DateTime.UtcNow.AddMinutes(-1)));
        }

        await FoundationTests.AssertErrorAsync(await GetAsync(client, token), HttpStatusCode.Unauthorized,
            ApplicationService.AccessTokenInvalid);
    }

    private async Task<(HttpClient Client, string Token, Guid ApplicationId)> SubmitAsync(string studentId)
    {
        var emails = new RecordingEmailSender();
        var client = SubmitApplicationTests.ClientWith(factory, emails);
        var response = await client.PostAsJsonAsync(SubmitApplicationTests.OpenCampaignUrl,
            SubmitApplicationTests.Form(studentId, $"{studentId.ToLowerInvariant()}@gmail.com"));
        response.EnsureSuccessStatusCode();
        var applicationId = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var body = Assert.Single(emails.Sent).HtmlBody;
        var match = StatusLink().Match(body);
        Assert.True(match.Success, "The confirmation email must contain the /status#t=<token> link.");
        return (client, match.Groups[1].Value, applicationId);
    }

    private static Task<HttpResponseMessage> GetAsync(HttpClient client, string token)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, Url);
        request.Headers.Add(MyApplicationController.AccessTokenHeader, token);
        return client.SendAsync(request);
    }

    [GeneratedRegex("http://localhost:3000/status#t=([A-Za-z0-9_-]+)\"")]
    private static partial Regex StatusLink();
}
