using ClubRecruitment.Domain.Entities.Campaigns;

namespace ClubRecruitment.Domain.Entities.Slots;

// Schema first (T12): Hưng's T14 booking locks these rows. The slot API is the next PR.

/// <summary>Stored and returned as IN_PERSON, ONLINE.</summary>
public enum SlotMode
{
    InPerson,
    Online
}

/// <summary>Stored and returned as ACTIVE, CANCELLED.</summary>
public enum SlotStatus
{
    Active,
    Cancelled
}

/// <summary>
/// An INTERVIEW-round time slot of a campaign. Never deleted: cancelling sets Status = CANCELLED.
/// Capacity is the number of applicants; bookings (T14) count against it under a row lock.
/// </summary>
public sealed class InterviewSlot
{
    public Guid Id { get; set; }
    public Guid CampaignId { get; set; }
    public RecruitmentCampaign Campaign { get; set; } = null!;
    public DateTime StartAt { get; set; }
    public DateTime EndAt { get; set; }
    public int Capacity { get; set; }
    public SlotMode Mode { get; set; }

    /// <summary>Room or address; required when IN_PERSON.</summary>
    public string? Location { get; set; }

    /// <summary>Google Meet link typed by staff; required when ONLINE.</summary>
    public string? MeetUrl { get; set; }

    public string? Note { get; set; }
    public SlotStatus Status { get; set; } = SlotStatus.Active;
    public required string CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public string? CancelledBy { get; set; }
    public DateTime? CancelledAt { get; set; }
}
