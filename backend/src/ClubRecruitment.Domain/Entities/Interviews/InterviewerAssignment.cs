using ClubRecruitment.Domain.Common;
using ClubRecruitment.Domain.Entities.Identity;

namespace ClubRecruitment.Domain.Entities.Interviews;

public sealed class InterviewerAssignment : BaseEntity
{
    public Guid InterviewSlotId { get; set; }
    public Guid InterviewerId { get; set; }

    public InterviewSlot InterviewSlot { get; set; } = null!;
    public User Interviewer { get; set; } = null!;
}
