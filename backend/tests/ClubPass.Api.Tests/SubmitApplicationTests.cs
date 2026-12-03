using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ClubPass.Api.Features.Applications;
using ClubPass.Api.Features.Campaigns;
using ClubPass.Api.Infrastructure.Email;
using ClubPass.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ClubPass.Api.Tests;

public sealed class SubmitApplicationTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly string OpenCampaignUrl = $"/api/public/campaigns/{DemoDataSeeder.OpenCampaignId}/applications";

    [Fact]
    public async Task Submit_ValidForm_SavesExactlyTheFormFieldsWithConsent()
    {
        var emails = new RecordingEmailSender();
        var client = ClientWith(emails);

        var response = await client.PostAsJsonAsync(OpenCampaignUrl, Form("  se190101 ", "  Le.Thi.B@Gmail.com "));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var id = body.GetProperty("id").GetGuid();

        using var scope = factory.Services.CreateScope();
        var saved = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Applications.SingleAsync(a => a.Id == id);
        Assert.Equal("SE190101", saved.StudentId);
        Assert.Equal("le.thi.b@gmail.com", saved.Email);
        Assert.Equal(ApplicationService.ConsentVersion, saved.ConsentVersion);
        Assert.Equal("I understand and accept the challenges and requirements of the CLB Truyền thông recruitment process.", saved.ConsentText);
        Assert.Equal(saved.SubmittedAt, saved.ConsentedAt);

        var email = Assert.Single(emails.Sent, m => m.To == "le.thi.b@gmail.com");
        Assert.Equal(EmailType.ApplicationReceived, email.Type);
        Assert.Equal($"application:{id}:received", email.IdempotencyKey);
    }

    [Fact]
    public async Task Submit_MissingFields_ReturnsValidationErrorPerField()
    {
        var response = await factory.CreateClient().PostAsJsonAsync(OpenCampaignUrl, new { consentAccepted = true });

        var body = await FoundationTests.AssertErrorAsync(response, HttpStatusCode.BadRequest, "VALIDATION_ERROR");
        var fields = body.GetProperty("details").EnumerateObject().Select(p => p.Name).ToHashSet();
        Assert.Superset(fields, new HashSet<string> { "FullName", "StudentId", "Major", "Semester", "Email", "PhoneNumber", "FacebookUrl" });
    }

    [Fact]
    public async Task Submit_ConsentNotTicked_IsRejected()
    {
        var response = await factory.CreateClient().PostAsJsonAsync(OpenCampaignUrl, Form("SE190102") with { consentAccepted = false });

        await FoundationTests.AssertErrorAsync(response, HttpStatusCode.BadRequest, ApplicationService.ConsentRequired);
    }

    [Theory]
    [InlineData("https://example.com/a")]
    [InlineData("facebook.com/a")]
    [InlineData("https://facebook.com/")]
    public async Task Submit_NotAFacebookProfileLink_IsRejected(string url)
    {
        var response = await factory.CreateClient().PostAsJsonAsync(OpenCampaignUrl, Form("SE190103") with { facebookUrl = url });

        await FoundationTests.AssertErrorAsync(response, HttpStatusCode.BadRequest, ApplicationService.InvalidFacebookUrl);
    }

    [Fact]
    public async Task Submit_SameStudentIdTwice_IgnoringCase_IsRejected()
    {
        var client = factory.CreateClient();
        (await client.PostAsJsonAsync(OpenCampaignUrl, Form("SE190104"))).EnsureSuccessStatusCode();

        var response = await client.PostAsJsonAsync(OpenCampaignUrl, Form(" se190104", "other@gmail.com"));

        await FoundationTests.AssertErrorAsync(response, HttpStatusCode.Conflict, ApplicationService.DuplicateStudentId);
    }

    [Fact]
    public async Task Submit_SameStudentIdInParallel_ExactlyOneIsSaved()
    {
        var client = factory.CreateClient();

        var responses = await Task.WhenAll(Enumerable.Range(0, 6)
            .Select(_ => client.PostAsJsonAsync(OpenCampaignUrl, Form("SE190105"))));

        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.All(responses.Where(r => r.StatusCode != HttpStatusCode.Created),
            r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
    }

    [Theory]
    [InlineData(CampaignStatus.Closed, 0, HttpStatusCode.Conflict, "CAMPAIGN_CLOSED")]
    [InlineData(CampaignStatus.Cancelled, 0, HttpStatusCode.Conflict, "CAMPAIGN_CLOSED")]
    [InlineData(CampaignStatus.Published, 1, HttpStatusCode.Conflict, "CAMPAIGN_CLOSED")]   // not open yet
    [InlineData(CampaignStatus.Published, -1, HttpStatusCode.Conflict, "CAMPAIGN_CLOSED")]  // already past CloseAt
    [InlineData(CampaignStatus.Draft, 0, HttpStatusCode.NotFound, "CAMPAIGN_NOT_FOUND")]
    public async Task Submit_CampaignNotAcceptingApplications_IsRejected(
        CampaignStatus status, int shiftDays, HttpStatusCode expectedStatus, string expectedCode)
    {
        var campaignId = await AddCampaignAsync(status, shiftDays);

        var response = await factory.CreateClient()
            .PostAsJsonAsync($"/api/public/campaigns/{campaignId}/applications", Form("SE190106"));

        await FoundationTests.AssertErrorAsync(response, expectedStatus, expectedCode);
    }

    [Fact]
    public async Task Submit_UnknownCampaign_ReturnsNotFound()
    {
        var response = await factory.CreateClient()
            .PostAsJsonAsync($"/api/public/campaigns/{Guid.NewGuid()}/applications", Form("SE190107"));

        await FoundationTests.AssertErrorAsync(response, HttpStatusCode.NotFound, ApplicationService.CampaignNotFound);
    }

    [Fact]
    public async Task Submit_EmailProviderDown_ApplicationIsStillSaved()
    {
        var client = ClientWith(new FailingEmailSender());

        var response = await client.PostAsJsonAsync(OpenCampaignUrl, Form("SE190108"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var scope = factory.Services.CreateScope();
        Assert.True(await scope.ServiceProvider.GetRequiredService<AppDbContext>().Applications
            .AnyAsync(a => a.StudentId == "SE190108"));
    }

    private HttpClient ClientWith(IEmailSender sender) =>
        factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton(sender))).CreateClient();

    private async Task<Guid> AddCampaignAsync(CampaignStatus status, int shiftDays)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTime.UtcNow;
        var campaign = new RecruitmentCampaign
        {
            Id = Guid.NewGuid(),
            ClubId = DemoDataSeeder.CodingClubId,
            Title = $"Test {status} {shiftDays}",
            Status = status,
            OpenAt = now.AddDays(shiftDays).AddDays(shiftDays > 0 ? 0 : -10),
            CloseAt = shiftDays < 0 ? now.AddDays(-1) : now.AddDays(10 + shiftDays),
            CreatedAt = now,
            UpdatedAt = now
        };
        db.RecruitmentCampaigns.Add(campaign);
        await db.SaveChangesAsync();
        return campaign.Id;
    }

    private static FormBody Form(string studentId, string email = "applicant@gmail.com") =>
        new("Lê Thị B", studentId, "Kỹ thuật phần mềm", "5", email, "0912345678", "https://www.facebook.com/le.thi.b", true);

    private sealed record FormBody(string fullName, string studentId, string major, string semester, string email,
        string phoneNumber, string facebookUrl, bool consentAccepted);

    private sealed class RecordingEmailSender : IEmailSender
    {
        public ConcurrentBag<EmailMessage> Sent { get; } = [];

        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
        {
            Sent.Add(message);
            return Task.CompletedTask;
        }
    }

    private sealed class FailingEmailSender : IEmailSender
    {
        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken) =>
            throw new HttpRequestException("Email provider unavailable");
    }
}
