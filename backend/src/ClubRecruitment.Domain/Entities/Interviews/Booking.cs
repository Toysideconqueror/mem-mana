using ClubRecruitment.Domain.Common;
using ClubRecruitment.Domain.Entities.Applications;
using ClubRecruitment.Domain.Enums;

namespace ClubRecruitment.Domain.Entities.Interviews;

public sealed class Booking : BaseEntity
{
    public Guid ApplicationId { get; set; }
    public Guid InterviewSlotId { get; set; }
    public int RoundNumber { get; set; } // Strictly 1 or 2
    public BookingStatus Status { get; set; } = BookingStatus.Active;

    public Application Application { get; set; } = null!;
    public InterviewSlot InterviewSlot { get; set; } = null!;
}
