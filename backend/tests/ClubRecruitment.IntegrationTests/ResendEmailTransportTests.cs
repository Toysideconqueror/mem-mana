using System.Net;
using System.Text.Json;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Domain.Entities.EmailDeliveries;
using ClubRecruitment.Infrastructure.Email;
using Microsoft.Extensions.Configuration;

namespace ClubRecruitment.IntegrationTests;

/// <summary>T19: the Resend HTTP transport, against a fake HTTP handler (no network, no API key).</summary>
public sealed class ResendEmailTransportTests
{
    [Theory]
    [InlineData(null, null, null, 0)]                                   // not asked for: no warning
    [InlineData("Logging", null, null, 0)]
    [InlineData("Resend", null, "team@club.test", 1)]                   // no key: only logged
    [InlineData("resend", "REPLACE_WITH_RESEND_API_KEY", "team@club.test", 1)]
    [InlineData("Resend", "re_123", null, 1)]                           // no sender: every send fails
    [InlineData("Resend", "re_123", "team@club.test", 0)]
    public void ConfigurationWarnings_FlagSettingsThatSilentlyStopEmails(
        string? provider, string? apiKey, string? fromEmail, int expected)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Email:Provider"] = provider, ["Email:Resend:ApiKey"] = apiKey, ["Email:FromEmail"] = fromEmail
        }).Build();

        Assert.Equal(expected, ResendEmailTransport.ConfigurationWarnings(configuration).Count);
    }

    private static readonly EmailMessage Message = new(EmailType.ApplicationReceived, "application:42:received",
        "ung.vien@gmail.com", "Đã nhận hồ sơ", "<p>Xin chào</p>");

    [Fact]
    public async Task Send_PostsToResend_WithSenderAndIdempotencyKey()
    {
        var handler = new FakeHandler(HttpStatusCode.OK, """{"id":"abc"}""");
        var transport = Transport(handler);

        await transport.SendAsync(Message, CancellationToken.None);

        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("https://api.resend.test/emails", request.Uri);
        Assert.Equal("application:42:received", request.IdempotencyKey);
        using var body = JsonDocument.Parse(request.Body);
        Assert.Equal("CLB Tuyển thành viên <tuyen@clb.test>", body.RootElement.GetProperty("from").GetString());
        Assert.Equal("ung.vien@gmail.com", body.RootElement.GetProperty("to")[0].GetString());
        Assert.Equal("Đã nhận hồ sơ", body.RootElement.GetProperty("subject").GetString());
        Assert.Equal("<p>Xin chào</p>", body.RootElement.GetProperty("html").GetString());
    }

    [Fact]
    public async Task Send_ProviderRefuses_Throws_SoTheDeliveryIsStoredAsFailed()
    {
        var transport = Transport(new FakeHandler(HttpStatusCode.UnprocessableEntity, """{"message":"bad from"}"""));

        var error = await Assert.ThrowsAsync<HttpRequestException>(() =>
            transport.SendAsync(Message, CancellationToken.None));

        Assert.Contains("422", error.Message);
        Assert.Contains("bad from", error.Message);
    }

    [Theory]
    [InlineData("Resend", "re_live_key", true)]
    [InlineData("resend", "re_live_key", true)]
    [InlineData("Resend", "REPLACE_WITH_RESEND_API_KEY", false)]
    [InlineData("Resend", "", false)]
    [InlineData("Logging", "re_live_key", false)]
    public void IsConfigured_NeedsTheResendProviderAndARealKey(string provider, string key, bool expected)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Email:Provider"] = provider, ["Email:Resend:ApiKey"] = key
        }).Build();

        Assert.Equal(expected, ResendEmailTransport.IsConfigured(configuration));
    }

    private static ResendEmailTransport Transport(FakeHandler handler)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Email:FromEmail"] = "tuyen@clb.test", ["Email:FromName"] = "CLB Tuyển thành viên"
        }).Build();
        return new ResendEmailTransport(new HttpClient(handler) { BaseAddress = new Uri("https://api.resend.test/") },
            configuration);
    }

    private sealed record SeenRequest(HttpMethod Method, string Uri, string? IdempotencyKey, string Body);

    private sealed class FakeHandler(HttpStatusCode status, string responseBody) : HttpMessageHandler
    {
        public List<SeenRequest> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Requests.Add(new SeenRequest(request.Method, request.RequestUri!.ToString(),
                request.Headers.TryGetValues("Idempotency-Key", out var keys) ? keys.Single() : null,
                await request.Content!.ReadAsStringAsync(cancellationToken)));
            return new HttpResponseMessage(status) { Content = new StringContent(responseBody) };
        }
    }
}
