using ClubRecruitment.Domain.Entities.Applications;
using ClubRecruitment.Domain.Entities.Slots;

namespace ClubRecruitment.Domain.Entities.Bookings;

/// <summary>Stored and returned as ACTIVE, CANCELLED.</summary>
public enum BookingStatus
{
    Active,
    Cancelled
}

/// <summary>
/// T14: the interview slot an invited applicant picked. At most one ACTIVE booking per application (unique index);
/// a change (T15) cancels the old row and adds a new one in the same transaction. Never deleted.
/// </summary>
public sealed class InterviewBooking
{
    public Guid Id { get; set; }
    public Guid ApplicationId { get; set; }
    public Application Application { get; set; } = null!;
    public Guid SlotId { get; set; }
    public InterviewSlot Slot { get; set; } = null!;
    public BookingStatus Status { get; set; } = BookingStatus.Active;
    public DateTime CreatedAt { get; set; }
    /// <summary>"APPLICANT" when the applicant changed slot, else the staff email that cancelled the slot.</summary>
    public string? CancelledBy { get; set; }
    public DateTime? CancelledAt { get; set; }
}
