using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ClubRecruitment.Application.Common.Interfaces;
using Google.Apis.Auth.OAuth2;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace ClubRecruitment.Infrastructure.Calendar;

public sealed class GoogleWorkspaceCalendarClient(
    HttpClient httpClient,
    IConfiguration configuration,
    ILogger<GoogleWorkspaceCalendarClient> logger) : IGoogleCalendarClient
{
    private const string CalendarScope = "https://www.googleapis.com/auth/calendar.events";

    public async Task<CalendarRemoteOutcome> UpsertSlotEventAsync(
        string googleCalendarId,
        string? existingExternalEventId,
        string summary,
        string description,
        DateTime startAtUtc,
        DateTime endAtUtc,
        bool autoCreateMeet,
        string fallbackLocationOrLink,
        IReadOnlyList<string> attendeeEmails,
        string deduplicationKey,
        CancellationToken cancellationToken = default)
    {
        var tokenOutcome = await AcquireAccessTokenAsync(cancellationToken);
        if (tokenOutcome.AccessToken is null)
        {
            return new CalendarRemoteOutcome(false, existingExternalEventId, null, tokenOutcome.Error);
        }

        try
        {
            var encodedCalId = Uri.EscapeDataString(googleCalendarId);
            var isCreate = string.IsNullOrWhiteSpace(existingExternalEventId);
            var url = isCreate
                ? $"https://www.googleapis.com/calendar/v3/calendars/{encodedCalId}/events?conferenceDataVersion={(autoCreateMeet ? 1 : 0)}"
                : $"https://www.googleapis.com/calendar/v3/calendars/{encodedCalId}/events/{Uri.EscapeDataString(existingExternalEventId!)}?conferenceDataVersion={(autoCreateMeet ? 1 : 0)}";

            var payload = new Dictionary<string, object?>
            {
                ["summary"] = summary,
                ["description"] = description,
                ["location"] = fallbackLocationOrLink,
                ["start"] = new { dateTime = startAtUtc.ToString("O"), timeZone = "UTC" },
                ["end"] = new { dateTime = endAtUtc.ToString("O"), timeZone = "UTC" },
                ["attendees"] = attendeeEmails.Distinct(StringComparer.OrdinalIgnoreCase).Select(e => new { email = e }).ToArray()
            };

            if (isCreate && autoCreateMeet)
            {
                payload["conferenceData"] = new
                {
                    createRequest = new
                    {
                        requestId = deduplicationKey,
                        conferenceSolutionKey = new { type = "hangoutsMeet" }
                    }
                };
            }

            using var request = new HttpRequestMessage(isCreate ? HttpMethod.Post : HttpMethod.Put, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokenOutcome.AccessToken);
            request.Content = JsonContent.Create(payload);

            using var response = await httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return new CalendarRemoteOutcome(
                    false,
                    existingExternalEventId,
                    null,
                    $"Google Calendar API returned HTTP {(int)response.StatusCode}.");
            }

            using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
            var eventId = doc.RootElement.TryGetProperty("id", out var idProp) ? idProp.GetString() : existingExternalEventId;
            var meetLink = doc.RootElement.TryGetProperty("hangoutLink", out var meetProp)
                ? meetProp.GetString()
                : fallbackLocationOrLink;

            return new CalendarRemoteOutcome(true, eventId, meetLink, null);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Google Calendar sync failed for calendar {CalendarId}", googleCalendarId);
            return new CalendarRemoteOutcome(false, existingExternalEventId, null, ex.Message);
        }
    }

    public async Task<CalendarRemoteOutcome> CancelSlotEventAsync(
        string googleCalendarId,
        string externalEventId,
        CancellationToken cancellationToken = default)
    {
        var tokenOutcome = await AcquireAccessTokenAsync(cancellationToken);
        if (tokenOutcome.AccessToken is null)
        {
            return new CalendarRemoteOutcome(false, externalEventId, null, tokenOutcome.Error);
        }

        try
        {
            var encodedCalId = Uri.EscapeDataString(googleCalendarId);
            var url = $"https://www.googleapis.com/calendar/v3/calendars/{encodedCalId}/events/{Uri.EscapeDataString(externalEventId)}";

            using var request = new HttpRequestMessage(HttpMethod.Delete, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokenOutcome.AccessToken);

            using var response = await httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode && (int)response.StatusCode != 410 && (int)response.StatusCode != 404)
            {
                return new CalendarRemoteOutcome(
                    false,
                    externalEventId,
                    null,
                    $"Google Calendar cancel returned HTTP {(int)response.StatusCode}.");
            }

            return new CalendarRemoteOutcome(true, externalEventId, null, null);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Google Calendar event cancel failed for event {ExternalEventId}", externalEventId);
            return new CalendarRemoteOutcome(false, externalEventId, null, ex.Message);
        }
    }

    private async Task<(string? AccessToken, string? Error)> AcquireAccessTokenAsync(CancellationToken cancellationToken)
    {
        var credentialsPath = configuration["Google:ServiceAccountCredentialsPath"];
        if (string.IsNullOrWhiteSpace(credentialsPath) || !File.Exists(credentialsPath))
        {
            return (null, "Google Workspace Service Account credentials are not configured (set Google__ServiceAccountCredentialsPath to a valid JSON key path).");
        }

        try
        {
            var credential = CredentialFactory.FromFile<ServiceAccountCredential>(credentialsPath)
                .ToGoogleCredential()
                .CreateScoped(CalendarScope);

            var delegatedUser = configuration["Google:CalendarImpersonatedUser"];
            if (!string.IsNullOrWhiteSpace(delegatedUser))
            {
                credential = credential.CreateWithUser(delegatedUser);
            }

            var token = await credential.UnderlyingCredential.GetAccessTokenForRequestAsync(cancellationToken: cancellationToken);
            return (token, null);
        }
        catch (Exception ex)
        {
            return (null, ex.Message);
        }
    }
}
