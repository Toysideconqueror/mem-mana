using ClubRecruitment.Domain.Common;
using ClubRecruitment.Domain.Entities.Identity;
using ClubRecruitment.Domain.Entities.Interviews;
using ClubRecruitment.Domain.Enums;
using ApplicantEntity = ClubRecruitment.Domain.Entities.Applications.Application;

namespace ClubRecruitment.Domain.Entities.Evaluations;

public sealed class InterviewEvaluation : BaseEntity
{
    public Guid ApplicationId { get; set; }
    public ApplicantEntity? Application { get; set; }

    public Guid SlotId { get; set; }
    public InterviewSlot? Slot { get; set; }

    public Guid InterviewerUserId { get; set; }
    public AppUser? Interviewer { get; set; }

    public EvaluationStatus Status { get; set; } = EvaluationStatus.DRAFT;
    public string? OverallComment { get; set; }
    public decimal TotalWeightedScore { get; set; }
    public DateTime? SubmittedAtUtc { get; set; }

    public ICollection<EvaluationDetail> Details { get; set; } = new List<EvaluationDetail>();
}
