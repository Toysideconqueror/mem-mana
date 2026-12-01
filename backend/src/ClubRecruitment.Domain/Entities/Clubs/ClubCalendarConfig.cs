using ClubRecruitment.Domain.Common;

namespace ClubRecruitment.Domain.Entities.Clubs;

public sealed class ClubCalendarConfig : BaseEntity
{
    public Guid ClubId { get; set; }
    public Club? Club { get; set; }

    public string GoogleCalendarId { get; set; } = string.Empty;
    public bool SyncEnabled { get; set; } = true;
    public bool AutoCreateGoogleMeet { get; set; } = true;
    public string? ManualDefaultMeetingLink { get; set; }
}
