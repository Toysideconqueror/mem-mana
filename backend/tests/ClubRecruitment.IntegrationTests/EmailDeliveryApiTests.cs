using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Domain.Entities.EmailDeliveries;
using ClubRecruitment.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ClubRecruitment.IntegrationTests;

/// <summary>
/// T19: every automatic email is recorded once per idempotency key, with SENT/FAILED status; a failure never undoes
/// the business change; CLUB_MANAGER retries a FAILED email without ever sending it twice.
/// </summary>
public sealed class EmailDeliveryApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly Guid ClubId = DemoDataSeeder.MediaClubId;

    [Fact]
    public async Task Submit_RecordsASentDelivery_BodyIsStoredEncrypted()
    {
        var transport = new TestTransport();
        var email = NewEmail();

        var applicationId = await SubmitAsync(transport, email);

        var sent = Assert.Single(transport.Sent, m => m.To == email);
        var row = await FindByToAsync(email);
        Assert.Equal(EmailType.ApplicationReceived, row.Type);
        Assert.Equal($"application:{applicationId}:received", row.IdempotencyKey);
        Assert.Equal(EmailDeliveryStatus.Sent, row.Status);
        Assert.Equal(1, row.AttemptCount);
        Assert.NotNull(row.SentAt);
        Assert.Null(row.LastError);
        Assert.Equal(applicationId, row.ApplicationId);
        Assert.Equal(ClubId, row.ClubId);
        Assert.Equal(sent.Subject, row.Subject);
        Assert.Contains("#t=", sent.HtmlBody);
        Assert.DoesNotContain("#t=", row.ProtectedBody);
        Assert.DoesNotContain(email, row.ProtectedBody);
    }

    [Fact]
    public async Task SameKey_SentTwiceOrInParallel_IsDeliveredOnce()
    {
        var transport = new TestTransport();
        var message = Message(NewEmail());

        await SendDirectAsync(transport, message);
        await SendDirectAsync(transport, message);
        await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => SendDirectAsync(transport, message)));

        Assert.Single(transport.Sent, m => m.IdempotencyKey == message.IdempotencyKey);
        Assert.Equal(1, await CountAsync(message.IdempotencyKey));
    }

    [Fact]
    public async Task ProviderDown_ApplicationIsSaved_DeliveryIsFailed_RetrySendsTheSameEmailOnce()
    {
        var transport = new TestTransport { Fail = true };
        var email = NewEmail();
        var applicationId = await SubmitAsync(transport, email);
        var failed = await FindByToAsync(email);
        Assert.Equal(EmailDeliveryStatus.Failed, failed.Status);
        Assert.Contains("provider unavailable", failed.LastError);
        Assert.Null(failed.SentAt);
        Assert.True(await ApplicationExistsAsync(applicationId));
        var original = Assert.Single(transport.Attempts, m => m.To == email);

        transport.Fail = false;
        var manager = await GrantAsync("MANAGER");
        var response = await SendAsync(transport, manager, HttpMethod.Post, $"/api/email-deliveries/{failed.Id}/retry");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("SENT", body.GetProperty("status").GetString());
        Assert.Equal(2, body.GetProperty("attemptCount").GetInt32());
        Assert.False(body.TryGetProperty("protectedBody", out _));
        var resent = Assert.Single(transport.Sent, m => m.To == email);
        Assert.Equal(original.HtmlBody, resent.HtmlBody);
        Assert.Equal(original.Subject, resent.Subject);

        var again = await SendAsync(transport, manager, HttpMethod.Post, $"/api/email-deliveries/{failed.Id}/retry");
        await FoundationTests.AssertErrorAsync(again, HttpStatusCode.Conflict, "EMAIL_ALREADY_SENT");
        Assert.Single(transport.Sent, m => m.To == email);
    }

    [Fact]
    public async Task Retry_StillFailing_StaysFailed_CountsTheAttempt()
    {
        var transport = new TestTransport { Fail = true };
        var email = NewEmail();
        await SubmitAsync(transport, email);
        var failed = await FindByToAsync(email);
        var manager = await GrantAsync("MANAGER");

        var response = await SendAsync(transport, manager, HttpMethod.Post, $"/api/email-deliveries/{failed.Id}/retry");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var row = await FindByToAsync(email);
        Assert.Equal(EmailDeliveryStatus.Failed, row.Status);
        Assert.Equal(2, row.AttemptCount);
        Assert.Equal(2, transport.Attempts.Count(m => m.To == email));
    }

    [Fact]
    public async Task Retry_InParallel_SendsOnce()
    {
        var transport = new TestTransport { Fail = true };
        var email = NewEmail();
        await SubmitAsync(transport, email);
        var failed = await FindByToAsync(email);
        var manager = await GrantAsync("MANAGER");
        transport.Fail = false;
        transport.Delay = TimeSpan.FromMilliseconds(200);

        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ =>
            SendAsync(transport, manager, HttpMethod.Post, $"/api/email-deliveries/{failed.Id}/retry")));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        foreach (var response in responses.Where(r => r.StatusCode != HttpStatusCode.OK))
        {
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            var code = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString();
            Assert.Contains(code, new[] { "EMAIL_DELIVERY_IN_PROGRESS", "EMAIL_ALREADY_SENT" });
        }

        Assert.Single(transport.Sent, m => m.To == email);
        Assert.Equal(2, (await FindByToAsync(email)).AttemptCount);
    }

    [Fact]
    public async Task Retry_UnreadableContent_IsAConflict_AndStaysFailed()
    {
        var transport = new TestTransport { Fail = true };
        var email = NewEmail();
        await SubmitAsync(transport, email);
        var failed = await FindByToAsync(email);
        await ExecuteAsync($"""UPDATE "EmailDeliveries" SET "ProtectedBody" = 'v1:broken' WHERE "Id" = {failed.Id}""");
        transport.Fail = false;
        var manager = await GrantAsync("MANAGER");

        var response = await SendAsync(transport, manager, HttpMethod.Post, $"/api/email-deliveries/{failed.Id}/retry");

        await FoundationTests.AssertErrorAsync(response, HttpStatusCode.Conflict, "EMAIL_CONTENT_UNAVAILABLE");
        Assert.Equal(EmailDeliveryStatus.Failed, (await FindByToAsync(email)).Status);
        Assert.DoesNotContain(transport.Sent, m => m.To == email);
    }

    [Fact]
    public async Task Retry_AlreadySent_WithUnreadableContent_IsStillReportedAsAlreadySent()
    {
        var transport = new TestTransport();
        var email = NewEmail();
        await SubmitAsync(transport, email);
        var sent = await FindByToAsync(email);
        await ExecuteAsync($"""UPDATE "EmailDeliveries" SET "ProtectedBody" = 'v1:broken' WHERE "Id" = {sent.Id}""");
        var manager = await GrantAsync("MANAGER");

        var response = await SendAsync(transport, manager, HttpMethod.Post, $"/api/email-deliveries/{sent.Id}/retry");

        await FoundationTests.AssertErrorAsync(response, HttpStatusCode.Conflict, "EMAIL_ALREADY_SENT");
        Assert.Single(transport.Sent, m => m.To == email);
    }

    [Fact]
    public async Task List_ForManagerAndRecruiter_NewestFirst_FiltersByStatusAndType_WithoutBody()
    {
        var transport = new TestTransport { Fail = true };
        var failedEmail = NewEmail();
        await SubmitAsync(transport, failedEmail);
        transport.Fail = false;
        var sentEmail = NewEmail();
        await SubmitAsync(transport, sentEmail);
        var manager = await GrantAsync("MANAGER");
        var recruiter = await GrantAsync("RECRUITER");

        foreach (var token in new[] { manager, recruiter })
        {
            var all = await ListAsync(transport, token, "");
            var mine = all.Where(d => d.GetProperty("toEmail").GetString() is var to && (to == failedEmail || to == sentEmail))
                .Select(d => d.GetProperty("toEmail").GetString()!).ToArray();
            Assert.Equal([sentEmail, failedEmail], mine);
            Assert.All(all, d => Assert.False(d.TryGetProperty("protectedBody", out _)));
            Assert.All(all, d => Assert.False(d.TryGetProperty("htmlBody", out _)));

            var failed = await ListAsync(transport, token, "?status=FAILED&type=APPLICATION_RECEIVED");
            Assert.Contains(failed, d => d.GetProperty("toEmail").GetString() == failedEmail);
            Assert.DoesNotContain(failed, d => d.GetProperty("toEmail").GetString() == sentEmail);
            Assert.All(failed, d => Assert.Equal("FAILED", d.GetProperty("status").GetString()));
            Assert.Empty(await ListAsync(transport, token, "?type=FINAL_RESULT"));
        }
    }

    [Theory]
    [InlineData("RECRUITER", true)]
    [InlineData("INTERVIEWER", false)]
    [InlineData("OTHER_CLUB_MANAGER", false)]
    public async Task Retry_NeedsClubManager_ListNeedsManagerOrRecruiter(string who, bool canList)
    {
        var transport = new TestTransport { Fail = true };
        var email = NewEmail();
        await SubmitAsync(transport, email);
        var failed = await FindByToAsync(email);
        transport.Fail = false;
        var token = who == "OTHER_CLUB_MANAGER"
            ? await GrantAsync("MANAGER", DemoDataSeeder.CodingClubId)
            : await GrantAsync(who);

        var retry = await SendAsync(transport, token, HttpMethod.Post, $"/api/email-deliveries/{failed.Id}/retry");
        var list = await SendAsync(transport, token, HttpMethod.Get, $"/api/clubs/{ClubId}/email-deliveries");

        await FoundationTests.AssertErrorAsync(retry, HttpStatusCode.Forbidden, "CLUB_PERMISSION_REQUIRED");
        if (canList)
        {
            Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        }
        else
        {
            await FoundationTests.AssertErrorAsync(list, HttpStatusCode.Forbidden, "CLUB_PERMISSION_REQUIRED");
        }

        Assert.Equal(EmailDeliveryStatus.Failed, (await FindByToAsync(email)).Status);
        Assert.DoesNotContain(transport.Sent, m => m.To == email);
    }

    [Fact]
    public async Task UnknownDeliveryOrClub_IsNotFound_Anonymous_IsUnauthorized()
    {
        var transport = new TestTransport();
        var admin = await LoginAsync(transport, ApiFactory.SystemAdminEmail);

        var retry = await SendAsync(transport, admin, HttpMethod.Post, $"/api/email-deliveries/{Guid.NewGuid()}/retry");
        var list = await SendAsync(transport, admin, HttpMethod.Get, $"/api/clubs/{Guid.NewGuid()}/email-deliveries");
        var anonymous = await Factory(transport).GetAsync($"/api/clubs/{ClubId}/email-deliveries");

        await FoundationTests.AssertErrorAsync(retry, HttpStatusCode.NotFound, "EMAIL_DELIVERY_NOT_FOUND");
        await FoundationTests.AssertErrorAsync(list, HttpStatusCode.NotFound, "CLUB_NOT_FOUND");
        await FoundationTests.AssertErrorAsync(anonymous, HttpStatusCode.Unauthorized, "UNAUTHORIZED");
    }

    private static string NewEmail() => $"ung.vien.{Guid.NewGuid():N}@gmail.com";

    private static string NewStudentId() => $"SE{Random.Shared.Next(100000, 999999)}";

    private static EmailMessage Message(string to) => new(EmailType.FinalResult, $"test:{Guid.NewGuid()}:final", to,
        "Kết quả cuối", "<p>Kết quả</p>");

    private readonly ConcurrentDictionary<TestTransport, WebApplicationFactory<Program>> _apps = new();

    private WebApplicationFactory<Program> App(TestTransport transport) => _apps.GetOrAdd(transport, t =>
        factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton<IEmailTransport>(t))));

    private HttpClient Factory(TestTransport transport) => App(transport).CreateClient();

    private async Task<Guid> SubmitAsync(TestTransport transport, string email)
    {
        var response = await Factory(transport).PostAsJsonAsync(SubmitApplicationTests.OpenCampaignUrl,
            SubmitApplicationTests.Form(NewStudentId(), email));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    /// <summary>Calls the registered IEmailSender inside the app, as T14/T15/T18 will.</summary>
    private async Task SendDirectAsync(TestTransport transport, EmailMessage message)
    {
        using var scope = App(transport).Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IEmailSender>().SendAsync(message, CancellationToken.None);
    }

    private async Task<string> GrantAsync(string role, Guid? clubId = null)
    {
        var club = clubId ?? ClubId;
        var email = $"staff.{Guid.NewGuid():N}@gmail.com";
        var client = factory.CreateClient();
        var admin = await LoginAsync(client, ApiFactory.SystemAdminEmail);
        var request = new HttpRequestMessage(HttpMethod.Post, role == "MANAGER"
            ? $"/api/admin/clubs/{club}/managers"
            : $"/api/clubs/{club}/staff")
        {
            Content = JsonContent.Create(role == "MANAGER" ? (object)new { email } : new { email, role })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", admin);
        Assert.Equal(HttpStatusCode.Created, (await client.SendAsync(request)).StatusCode);
        return await LoginAsync(client, email);
    }

    private Task<string> LoginAsync(TestTransport transport, string email) => LoginAsync(Factory(transport), email);

    private static async Task<string> LoginAsync(HttpClient client, string email)
    {
        var response = await client.PostAsJsonAsync("/api/dev/login", new { email });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString()!;
    }

    private Task<HttpResponseMessage> SendAsync(TestTransport transport, string token, HttpMethod method, string url)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return Factory(transport).SendAsync(request);
    }

    private async Task<JsonElement[]> ListAsync(TestTransport transport, string token, string query)
    {
        var response = await SendAsync(transport, token, HttpMethod.Get, $"/api/clubs/{ClubId}/email-deliveries{query}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement[]>())!;
    }

    private async Task<EmailDelivery> FindByToAsync(string to)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().EmailDeliveries.AsNoTracking()
            .SingleAsync(d => d.ToEmail == to);
    }

    private async Task<int> CountAsync(string key)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().EmailDeliveries
            .CountAsync(d => d.IdempotencyKey == key);
    }

    private async Task<bool> ApplicationExistsAsync(Guid applicationId)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Applications.AnyAsync(a => a.Id == applicationId);
    }

    private async Task ExecuteAsync(FormattableString sql)
    {
        using var scope = factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.ExecuteSqlAsync(sql);
    }
}

/// <summary>Stands in for the HTTP email provider. Sent = accepted by the provider; Attempts = every call.</summary>
public sealed class TestTransport : IEmailTransport
{
    public volatile bool Fail;
    public TimeSpan Delay { get; set; } = TimeSpan.Zero;
    public ConcurrentBag<EmailMessage> Attempts { get; } = [];
    public ConcurrentBag<EmailMessage> Sent { get; } = [];

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        Attempts.Add(message);
        if (Delay > TimeSpan.Zero)
        {
            await Task.Delay(Delay, CancellationToken.None);
        }

        if (Fail)
        {
            throw new HttpRequestException("Email provider unavailable");
        }

        Sent.Add(message);
    }
}
