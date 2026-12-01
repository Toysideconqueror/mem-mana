using ClubRecruitment.Domain.Common;
using ClubRecruitment.Domain.Entities.Identity;
using ApplicantEntity = ClubRecruitment.Domain.Entities.Applications.Application;

namespace ClubRecruitment.Domain.Entities.Interviews;

public sealed class InterviewAssignment : BaseEntity
{
    public Guid SlotId { get; set; }
    public InterviewSlot? Slot { get; set; }

    public Guid InterviewerUserId { get; set; }
    public AppUser? Interviewer { get; set; }

    public Guid? ApplicationId { get; set; }
    public ApplicantEntity? Application { get; set; }

    public Guid AssignedByUserId { get; set; }
    public DateTime AssignedAtUtc { get; set; }

    public bool IsActive { get; set; } = true;
    public DateTime? RevokedAtUtc { get; set; }
}
