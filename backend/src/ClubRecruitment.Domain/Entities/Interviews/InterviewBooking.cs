using ClubRecruitment.Domain.Common;
using ClubRecruitment.Domain.Enums;
using ApplicantEntity = ClubRecruitment.Domain.Entities.Applications.Application;

namespace ClubRecruitment.Domain.Entities.Interviews;

public sealed class InterviewBooking : BaseEntity
{
    public Guid ApplicationId { get; set; }
    public ApplicantEntity? Application { get; set; }

    public Guid SlotId { get; set; }
    public InterviewSlot? Slot { get; set; }

    public BookingStatus Status { get; set; } = BookingStatus.ACTIVE;
    public AttendanceStatus AttendanceStatus { get; set; } = AttendanceStatus.UNMARKED;

    public DateTime BookedAtUtc { get; set; }
    public DateTime? LastRescheduledAtUtc { get; set; }
    public DateTime? CancelledAtUtc { get; set; }
    public string? LastIdempotencyKey { get; set; }
}
