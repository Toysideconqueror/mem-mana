using ClubRecruitment.Domain.Common;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Enums;

namespace ClubRecruitment.Domain.Entities.Interviews;

public sealed class CalendarSyncEvent : BaseEntity
{
    public Guid ClubId { get; set; }
    public Club? Club { get; set; }

    public Guid SlotId { get; set; }
    public InterviewSlot? Slot { get; set; }

    public string DeduplicationKey { get; set; } = string.Empty;
    public string? ExternalEventId { get; set; }
    public string? MeetLink { get; set; }

    public CalendarSyncStatus Status { get; set; } = CalendarSyncStatus.PENDING;
    public int RetryCount { get; set; }
    public DateTime? LastSyncedAtUtc { get; set; }
    public string? LastError { get; set; }
}
