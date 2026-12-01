using ClubRecruitment.Domain.Enums;

namespace ClubRecruitment.Application.DTOs.Calendar;

public sealed record ClubCalendarConfigResponse(
    Guid Id,
    Guid ClubId,
    string GoogleCalendarId,
    bool SyncEnabled,
    bool AutoCreateGoogleMeet,
    string? ManualDefaultMeetingLink);

public sealed record CalendarSyncEventResponse(
    Guid Id,
    Guid ClubId,
    Guid SlotId,
    string? ExternalEventId,
    string? MeetLink,
    CalendarSyncStatus Status,
    int RetryCount,
    DateTime? LastSyncedAtUtc,
    string? LastError);
