using ClubRecruitment.Domain.Entities.Applications;

namespace ClubRecruitment.Domain.Entities.Bookings;

/// <summary>Stored and returned as BOOKED, CHANGED, CANCELLED.</summary>
public enum BookingAction
{
    Booked,
    Changed,
    Cancelled
}

/// <summary>
/// T15: every booking event of an application (old slot, new slot, when, who). The applicant's idempotencyKey is
/// unique per application, so pressing the button twice replays the first result instead of acting again.
/// </summary>
public sealed class BookingHistory
{
    public Guid Id { get; set; }
    public Guid ApplicationId { get; set; }
    public Application Application { get; set; } = null!;
    public BookingAction Action { get; set; }
    public Guid? OldSlotId { get; set; }
    public Guid? NewSlotId { get; set; }
    /// <summary>The ACTIVE booking after this event (null when the event cancelled it).</summary>
    public Guid? BookingId { get; set; }
    /// <summary>"APPLICANT" or the staff email.</summary>
    public required string Actor { get; set; }
    /// <summary>Sent by the applicant's browser; null for staff actions.</summary>
    public string? IdempotencyKey { get; set; }
    public DateTime CreatedAt { get; set; }
}
