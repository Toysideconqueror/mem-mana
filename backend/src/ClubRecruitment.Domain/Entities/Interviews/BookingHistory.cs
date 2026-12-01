using ClubRecruitment.Domain.Common;
using ClubRecruitment.Domain.Enums;
using ApplicantEntity = ClubRecruitment.Domain.Entities.Applications.Application;

namespace ClubRecruitment.Domain.Entities.Interviews;

public sealed class BookingHistory : BaseEntity
{
    public Guid BookingId { get; set; }
    public InterviewBooking? Booking { get; set; }

    public Guid ApplicationId { get; set; }
    public ApplicantEntity? Application { get; set; }

    public Guid? OldSlotId { get; set; }
    public InterviewSlot? OldSlot { get; set; }

    public Guid NewSlotId { get; set; }
    public InterviewSlot? NewSlot { get; set; }

    public DateTime ChangedAtUtc { get; set; }
    public BookingActorType ActorType { get; set; }
    public Guid? ActorUserId { get; set; }

    public string? Reason { get; set; }
    public string? IdempotencyKey { get; set; }
}
