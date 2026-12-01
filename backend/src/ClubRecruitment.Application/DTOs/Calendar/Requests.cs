using System.ComponentModel.DataAnnotations;

namespace ClubRecruitment.Application.DTOs.Calendar;

public sealed record UpsertClubCalendarConfigRequest(
    [Required][MaxLength(256)] string GoogleCalendarId,
    bool SyncEnabled = true,
    bool AutoCreateGoogleMeet = true,
    [MaxLength(500)] string? ManualDefaultMeetingLink = null);
