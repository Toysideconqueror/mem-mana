using ClubRecruitment.Domain.Common;
using ClubRecruitment.Domain.Entities.Identity;
using ClubRecruitment.Domain.Entities.Interviews;
using ClubRecruitment.Domain.Entities.Recruitment;

namespace ClubRecruitment.Domain.Entities.Evaluations;

public sealed class EvaluationViewPermission : BaseEntity
{
    public Guid CampaignId { get; set; }
    public RecruitmentCampaign? Campaign { get; set; }

    public Guid ViewerUserId { get; set; }
    public AppUser? Viewer { get; set; }

    public Guid? SlotId { get; set; }
    public InterviewSlot? Slot { get; set; }

    public Guid? EvaluationId { get; set; }
    public InterviewEvaluation? Evaluation { get; set; }

    public Guid GrantedByUserId { get; set; }
    public DateTime GrantedAtUtc { get; set; }

    public bool IsActive { get; set; } = true;
    public DateTime? RevokedAtUtc { get; set; }
}
