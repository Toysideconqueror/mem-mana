using System.Net.Http.Json;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.Services;
using Microsoft.Extensions.Configuration;

namespace ClubRecruitment.Infrastructure.Email;

/// <summary>
/// Sends through the Resend HTTP API (Render free blocks SMTP). Selected when Email:Provider = Resend and an
/// API key is set. The IdempotencyKey is passed as Resend's Idempotency-Key header, so a retry that reaches
/// Resend twice still sends one email. Throws on any non-2xx answer; EmailDeliveryService stores it as FAILED.
/// </summary>
public sealed class ResendEmailTransport(HttpClient http, IConfiguration configuration) : IEmailTransport
{
    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        var fromEmail = configuration["Email:FromEmail"]
            ?? throw new InvalidOperationException("Email:FromEmail is required for Resend.");
        var fromName = configuration["Email:FromName"];
        var from = string.IsNullOrWhiteSpace(fromName) ? fromEmail : $"{fromName} <{fromEmail}>";

        using var request = new HttpRequestMessage(HttpMethod.Post, "emails")
        {
            Content = JsonContent.Create(new
            {
                from,
                to = new[] { message.To },
                subject = message.Subject,
                html = message.HtmlBody
            })
        };
        // Resend keeps idempotency keys for 24 hours and caps them at 256 characters.
        request.Headers.Add("Idempotency-Key",
            message.IdempotencyKey.Length <= 256 ? message.IdempotencyKey : message.IdempotencyKey[..256]);

        using var response = await http.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            throw new HttpRequestException(
                $"Resend {(int)response.StatusCode}: {(body.Length > 500 ? body[..500] : body)}");
        }
    }

    /// <summary>True when Email:Provider is Resend and a real API key is configured.</summary>
    public static bool IsConfigured(IConfiguration configuration) =>
        string.Equals(configuration["Email:Provider"], "Resend", StringComparison.OrdinalIgnoreCase) &&
        configuration["Email:Resend:ApiKey"] is { Length: > 0 } key &&
        !key.StartsWith("REPLACE_", StringComparison.Ordinal);

    /// <summary>
    /// Email settings that would silently stop real emails, logged as warnings at startup: Email:Provider is
    /// Resend without a real API key (only the log is used), or Resend is on without Email:FromEmail (every send
    /// would be stored as FAILED). Empty when emails will go out, or when Resend is not asked for.
    /// </summary>
    public static IReadOnlyList<string> ConfigurationWarnings(IConfiguration configuration)
    {
        if (!string.Equals(configuration["Email:Provider"], "Resend", StringComparison.OrdinalIgnoreCase))
        {
            return [];
        }

        if (!IsConfigured(configuration))
        {
            return ["Email:Provider is Resend but Email:Resend:ApiKey is missing or a placeholder: " +
                    "emails are only logged, none is sent."];
        }

        return string.IsNullOrWhiteSpace(configuration["Email:FromEmail"])
            ? ["Email:Provider is Resend but Email:FromEmail is empty: every email will fail."]
            : [];
    }
}
