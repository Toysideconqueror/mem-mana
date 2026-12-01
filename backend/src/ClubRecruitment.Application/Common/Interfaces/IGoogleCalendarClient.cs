namespace ClubRecruitment.Application.Common.Interfaces;

public sealed record CalendarRemoteOutcome(
    bool Succeeded,
    string? ExternalEventId,
    string? MeetLink,
    string? ErrorMessage);

public interface IGoogleCalendarClient
{
    Task<CalendarRemoteOutcome> UpsertSlotEventAsync(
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
        CancellationToken cancellationToken = default);

    Task<CalendarRemoteOutcome> CancelSlotEventAsync(
        string googleCalendarId,
        string externalEventId,
        CancellationToken cancellationToken = default);
}
